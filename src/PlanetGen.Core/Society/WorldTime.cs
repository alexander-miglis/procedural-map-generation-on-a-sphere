using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Society;

public enum Weekday { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday }

/// <summary>
/// A moment in the life of the world.
///
/// Everybody's doings are worked out from this and nothing else: nobody is stepped from frame to frame.
/// A day of the clock may pass in a day or in a few minutes, but a walk down the street has to look like
/// walking all the same. So a plan says when somebody arrives, and they set out as much earlier as the
/// way takes them at the pace the clock is running.
/// </summary>
/// <param name="Hours">Hours of the clock since the first midnight at longitude 0.</param>
/// <param name="Pace">Hours of the clock that go by in one second of somebody walking.</param>
public readonly record struct WorldTime(double Hours, double Pace)
{
    /// <summary>The clock at its usual rate: a day in three quarters of an hour.</summary>
    public const double UsualRate = 30;

    /// <param name="day">Whole days gone by.</param>
    /// <param name="clock">Hour of the day at longitude 0.</param>
    /// <param name="rate">Seconds of the clock to one real one. Past sixty, people hurry along with it.</param>
    public static WorldTime Of(int day, double clock, double rate) => new(day * 24.0 + clock, Math.Clamp(rate, 1, 60) / 3600);

    /// <summary>Hours since the first midnight here, by the sun.</summary>
    public double Local(Vec3 at) => Hours + at.Longitude * 12 / Math.PI;

    /// <summary>Hours of the clock that a way takes.</summary>
    public double Walk(double meters, double metersPerSecond = 1.25) => meters / metersPerSecond * Pace;

    /// <summary>Real seconds between two moments, as somebody walking counts them.</summary>
    public double Seconds(double hours) => hours / Pace;

    public static int DayOf(double local) => (int)Math.Floor(local / 24);
    public static double HourOf(double local) => local - 24 * Math.Floor(local / 24);
    public static Weekday WeekdayOf(int day) => (Weekday)(((day % 7) + 7) % 7);
}
