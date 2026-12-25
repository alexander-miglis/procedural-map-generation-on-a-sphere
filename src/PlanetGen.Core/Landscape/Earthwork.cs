using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

public enum EarthworkKind
{
    /// <summary>A river bed: rounded, with banks that ease up into the country around.</summary>
    River,
    /// <summary>A dug channel: flat bottom, steep sides, level banks to walk on.</summary>
    Canal,
    /// <summary>A lake basin around <see cref="Earthwork.A"/>, with a wandering shoreline.</summary>
    Lake,
    /// <summary>A strip levelled for a road.</summary>
    Road,
    /// <summary>Ground evened out, but not flattened, for building on.</summary>
    Terrace,
    /// <summary>A bank that carries a road up to a bridge. The one thing that may stand in a flood plain.</summary>
    Causeway
}

/// <summary>
/// One piece of shaped ground: a strip from A to B, or a basin about A.
///
/// Every kind is described the same way, by the highest and the lowest the ground may be at a given
/// distance from the axis. The result is <c>min(max(ground, every lowest), every highest)</c>, and
/// because min and max do not care about order, neither does anything that overlaps. The graphics
/// card applies these with its MIN and MAX blend modes, so the C# here and the shader agree by
/// construction. Highest is applied after lowest: a road bank may not dam a river. Causeways alone
/// come after that, and only add; they stop at the water's edge.
/// </summary>
public readonly record struct Earthwork(
    EarthworkKind Kind, Vec3 A, Vec3 B,
    double LevelA, double LevelB,     // water surface, or finished road level, metres above the sea
    double HalfA, double HalfB,       // half width; for a lake, its mean radius
    double Depth,                     // of water below the level; for a terrace, the unevenness left
    double Reach,                     // how far past the edge the ground is touched at all
    int Seed = 0,
    double BankA = 0, double BankB = 0,   // how steeply the ground may rise from the water; 0 for the usual
    double Levee = 0,                     // and how steeply it may fall away behind the bank
    double Plain = 0,                     // width of the level meadows between a river and the rise
    double FallA = 0, double FallB = 0)   // how steeply a river runs, metres a metre: its speed and its white water
{
    /// <summary>Height of a causeway at a point, or false if this is none or does not reach it.</summary>
    public bool Raises(Vec3 p, out double height)
    {
        height = double.NegativeInfinity;
        if (Kind != EarthworkKind.Causeway) return false;
        var frame = new LocalFrame(A);
        var (px, py) = frame.ToLocal(p);
        var (bx, by) = frame.ToLocal(B);
        double span = bx * bx + by * by, along = span > 1e-6 ? (px * bx + py * by) / span : 0, t = Math.Clamp(along, 0, 1);
        double edge = Math.Sqrt(Sq(px - bx * t) + Sq(py - by * t)) - (HalfA + (HalfB - HalfA) * t);
        if (edge >= Reach) return false;
        height = LevelA + (LevelB - LevelA) * RunOn(along, Math.Sqrt(span)) - 0.7 * Math.Max(0, edge);
        return true;
    }

    /// <summary>
    /// A road keeps climbing for a stride past the end of each piece. If the pieces ended level, every
    /// joint on a hill would be a step.
    /// </summary>
    private double RunOn(double along, double length)
    {
        double past = length > 0.01 ? HalfA / length : 0;
        return Math.Clamp(along, -past, 1 + past);
    }

    /// <summary>Highest and lowest the ground may be at a point, or false if this does not reach it.</summary>
    public bool Limits(Vec3 p, out double lowest, out double highest, out double edge)
    {
        lowest = double.NegativeInfinity;
        highest = double.PositiveInfinity;
        edge = double.PositiveInfinity;
        if (Kind == EarthworkKind.Causeway) return false;
        var frame = new LocalFrame(A);
        var (px, py) = frame.ToLocal(p);
        var (bx, by) = frame.ToLocal(B);
        double span = bx * bx + by * by;
        double along = span > 1e-6 ? (px * bx + py * by) / span : 0, t = Math.Clamp(along, 0, 1);
        double dx = px - bx * t, dy = py - by * t;
        double r = Math.Sqrt(dx * dx + dy * dy);
        double level = LevelA + (LevelB - LevelA) * (Kind == EarthworkKind.Road ? RunOn(along, Math.Sqrt(span)) : t);
        double half = HalfA + (HalfB - HalfA) * t;
        if (Kind == EarthworkKind.Lake) half *= Outline(Math.Atan2(dy, dx), Seed);

        edge = r - half;                                    // negative inside
        if (edge >= Reach) return false;
        double inside = Math.Clamp(1 - r / Math.Max(half, 1e-3), 0, 1);
        // Past the edge the limits open up, without bound by the time the reach runs out, so there
        // is never a step where the influence stops.
        double open = edge > 0 ? edge / (1 - edge / Reach) : 0;
        double bank = BankA + (BankB - BankA) * t;

        switch (Kind)
        {
            case EarthworkKind.River:
                highest = edge < 0 ? level - Depth * Math.Sqrt(1 - Sq(1 - inside)) 
                    : level + Math.Min(0.9, 0.5 * edge) + 0.015 * open + Math.Max(0.30, bank) * Math.Max(0, open - Plain);
                if (edge >= 0) lowest = level + Math.Min(0.7, 0.35 * edge) - Math.Max(0.10, Levee) * open;
                break;
            case EarthworkKind.Canal:
                highest = edge < 0 ? level - Depth * Math.Min(1, -edge / 1.2) : level + Math.Min(0.6, edge * 0.8) + 0.5 * Math.Max(0, open - 5);
                if (edge >= 0) lowest = level + Math.Min(0.6, edge * 0.8) - 0.35 * Math.Max(0, open - 5);
                break;
            case EarthworkKind.Lake:
                highest = edge < 0 ? level - Depth * Geo.Smooth(0, 0.55, inside) - Math.Min(1.2, -edge * 0.08) : level + Math.Max(0.22, bank) * open;
                if (edge >= 0) lowest = level + Math.Min(1.0, 0.10 * edge) - Math.Max(0.06, Levee) * open;
                break;
            case EarthworkKind.Road:
                highest = level + 0.45 * open;
                lowest = level - 0.55 * open;
                break;
            case EarthworkKind.Terrace:
                highest = level + Depth + 0.25 * open;
                lowest = level - Depth - 0.25 * open;
                break;
        }
        return true;
    }

    /// <summary>A lake's radius in a direction, relative to its mean. The shader has the same five waves.</summary>
    public static double Outline(double angle, int seed)
    {
        double sum = 1;
        for (int k = 2; k <= 6; k++)
            sum += OutlineSize(k, seed) * Math.Cos(k * angle + OutlinePhase(k, seed));
        return sum;
    }

    public static double OutlineSize(int k, int seed) => (0.10 + 0.22 * Geo.Hash(seed, k, 1)) / Math.Pow(k, 0.8);
    public static double OutlinePhase(int k, int seed) => 2 * Math.PI * Geo.Hash(seed, k, 2);

    /// <summary>Radius of a circle about the middle that this cannot reach out of.</summary>
    public double Extent => Reach + Math.Max(HalfA, HalfB) * (Kind == EarthworkKind.Lake ? 1.7 : 1) + 0.5 * Geo.Meters(A, B);

    private static double Sq(double v) => v * v;
}
