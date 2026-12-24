using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>
/// Turns the angular output of a grid search into a curve that something could flow or roll along.
///
/// Long routes are worked out a stretch at a time, near whoever is looking. For neighbouring
/// stretches to meet, each is smoothed together with the ones on either side and then cut back to
/// its own part: the smoothing at a joint sees the same points from both directions, so it gives
/// the same answer.
/// </summary>
internal static class Course
{
    /// <param name="before">Raw path of the previous stretch, ending where this one starts; may be empty.</param>
    /// <param name="path">Raw path of the stretch itself.</param>
    /// <param name="after">Raw path of the next, starting where this one ends; may be empty.</param>
    /// <param name="window">How far along the path a corner is spread, metres.</param>
    /// <param name="spacing">Distance between the points returned, about.</param>
    /// <param name="atJoints">
    /// The window where two stretches meet, metres; zero for the same as elsewhere. The route turns
    /// at those points and hardly between them, so that is where a corner needs the most rounding.
    /// </param>
    public static List<Vec3> Smooth(List<Vec3> before, List<Vec3> path, List<Vec3> after, double window, double spacing,
                                    double atJoints = 0)
    {
        var raw = new List<Vec3>(before);
        if (raw.Count > 0) raw.RemoveAt(raw.Count - 1);
        int first = raw.Count;
        raw.AddRange(path);
        int last = raw.Count - 1;
        raw.AddRange(after.Skip(1));

        var at = new double[raw.Count];
        for (int i = 1; i < raw.Count; i++) at[i] = at[i - 1] + Geo.Meters(raw[i - 1], raw[i]);
        double from = at[first], to = at[last], end = at[^1];
        int steps = Math.Max(1, (int)Math.Round((to - from) / spacing));

        var result = new List<Vec3>(steps + 1);
        for (int i = 0; i <= steps; i++)
        {
            double s = from + (to - from) * i / steps;
            // The window closes toward the true ends of the route, which must stay put.
            double w = window;
            if (atJoints > window)
                w += (atJoints - window) * (1 - Geo.Smooth(0, atJoints * 1.5, Math.Min(s - from, to - s)));
            w = Math.Min(w, Math.Min(s, end - s));
            result.Add(w < 1 ? Along(raw, at, s) : Average(raw, at, s, w));
        }
        return result;
    }

    private static Vec3 Average(List<Vec3> raw, double[] at, double s, double w)
    {
        Vec3 sum = Vec3.Zero;
        double weight = 0;
        const int taps = 12;
        for (int k = -taps; k <= taps; k++)
        {
            double u = k / (double)(taps + 1), g = 1 - u * u;
            g *= g;
            sum += Along(raw, at, s + u * w) * g;
            weight += g;
        }
        return (sum / weight).Normalized();
    }

    private static Vec3 Along(List<Vec3> raw, double[] at, double s)
    {
        int i = Array.BinarySearch(at, s);
        if (i >= 0) return raw[i];
        i = ~i;
        if (i <= 0) return raw[0];
        if (i >= raw.Count) return raw[^1];
        double t = (s - at[i - 1]) / Math.Max(at[i] - at[i - 1], 1e-9);
        return Vec3.Lerp(raw[i - 1], raw[i], t).Normalized();
    }
}
