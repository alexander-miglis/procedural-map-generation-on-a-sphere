namespace PlanetGen.App;

/// <summary>
/// Who flies, flies level. The eye keeps its height above the sea, whatever goes by underneath, and only a hill that comes
/// up to it lifts it over, from some way off already so that it does not go with a jerk. Whoever has come down to the ground is on foot, and goes up and down with that.
///
/// Everything else goes by the height over the ground, so that is what comes in and goes out: here it is made larger
/// where the ground falls away and smaller where it rises. If it has been changed in between, that was done by hand.
/// </summary>
internal sealed class Altitude
{
    /// <summary>Up to this height over the ground, metres, one walks.</summary>
    public const double Afoot = 3;

    /// <summary>Nearer to the ground than this nobody's eye gets, metres.</summary>
    private const double Least = 2;

    private double _level = double.NaN, _given;

    /// <summary>The height over the ground that was last asked for, when it was, metres. How fast one goes depends on it.</summary>
    public double Chosen { get; private set; }

    /// <summary>Whoever is put down somewhere else has not flown there.</summary>
    public void Restart() => _level = double.NaN;

    /// <param name="height">Over <paramref name="carried"/>, as it was given out last or as somebody wants it now, metres.</param>
    /// <param name="ground">Of the ground right under the eye above the sea, metres.</param>
    /// <param name="carried">The same without its bumps: what a walker is carried over, and what the height is counted from.</param>
    /// <param name="looming">How high the ground ahead is, less what one can still rise until one is there, metres above the sea.</param>
    /// <param name="follow">Stay at one height over the ground after all.</param>
    /// <param name="dt">Seconds flown since the last picture: none for who hangs still, and then nothing changes.</param>
    /// <returns>The height over <paramref name="carried"/> now.</returns>
    public double Hold(double height, double ground, double carried, double looming, bool follow, double dt)
    {
        if (double.IsNaN(_level) || height != _given)
        {
            bool asked = height != _given;
            height = Math.Max(Least, height);
            _level = double.IsNaN(_level) ? carried + height : _level + height - _given;
            if (asked) Chosen = height;
        }

        if (follow || Chosen <= Afoot)
        {
            height = Math.Max(Least, height);
            _level = carried + height;
            return _given = height;
        }
        double room = Math.Max(2.5, 0.15 * Chosen), late = Math.Clamp(dt, 0, 0.1);
        if (looming + room > _level) _level += (looming + room - _level) * (1 - Math.Exp(-late / 0.25));
        // The nearer the ground comes, the more of its way up the eye goes along, and it never gets all the way.
        double over = _level - ground;
        double kept = over >= room ? over : Least + (room - Least) * Math.Exp((over - room) / (room - Least));
        // On the far side it does not drop again: that is for whoever flies to say.
        if (kept > over) _level += (kept - over) * (1 - Math.Exp(-late / 0.3));
        return _given = ground + kept - carried;
    }
}
