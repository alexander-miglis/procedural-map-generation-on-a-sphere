namespace PlanetGen.Core.Society;

/// <summary>How children grow, by the year from three to thirteen.</summary>
public static class Stature
{
    /// <summary>Metres from the soles to the crown.</summary>
    public static double Height(int age) => 1.04 + 0.055 * (Math.Clamp(age, 3, 13) - 5);

    /// <summary>The head beside the rest of them, 1 for somebody grown.</summary>
    public static double Head(int age) => 1.34 - 0.034 * (Math.Clamp(age, 3, 13) - 5);
}
