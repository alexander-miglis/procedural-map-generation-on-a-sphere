namespace PlanetGen.App;

/// <summary>
/// Decides how many pixels are worth drawing. A screen shows a picture that is a millisecond late one whole refresh
/// later, and that is seen far sooner than a tenth fewer pixels. So as soon as pictures come late because the graphics
/// card cannot keep up, they are drawn a little smaller and stretched, and once there is room again, in full.
/// </summary>
internal sealed class Sharpness
{
    private static readonly double[] Steps = { 1, 0.92, 0.84, 0.76, 0.68, 0.6, 0.5 };

    private int _step, _seen;
    private double _card, _late, _calm, _patience = 4;
    private long _known;

    /// <summary>Share of the width and of the height that is drawn.</summary>
    public double Scale => Steps[_step];

    /// <param name="card">Milliseconds the graphics card has worked on the last picture that is known.</param>
    /// <param name="known">How many pictures that is known of.</param>
    /// <param name="between">Seconds since the picture before.</param>
    /// <param name="refresh">Seconds the screen takes for one.</param>
    public void Saw(double card, long known, double between, double refresh)
    {
        if (known == _known || between > 0.2) return;
        _known = known;
        // The first few after a change are still from before it.
        if (_seen++ < 8) { (_card, _late) = (card, 0); return; }
        _card += (card - _card) * 0.1;
        // Counts up while they come late, and down again somewhat faster than chance would make it go up.
        bool late = between > 1.4 * refresh;
        _late = Math.Clamp(_late + (late ? 1 : -0.25), 0, 12);
        _calm = _late > 2 || _card > 0.86e3 * refresh ? 0 : _calm + between;

        if (_late > 5 && _card > 0.8e3 * refresh && _step < Steps.Length - 1)
        {
            // Far enough down to stay there, by what the pixels cost.
            double pixels = 0.78e3 * refresh / _card * Scale * Scale;
            do _step++; while (_step < Steps.Length - 1 && Scale * Scale > pixels);
            // If it had only just gone up, that was too soon.
            _patience = _risen ? Math.Min(60, _patience * 2) : _patience;
            Settle(false);
        }
        else if (_step > 0 && _calm > _patience && _card * Math.Pow(Steps[_step - 1] / Scale, 2) < 0.95e3 * refresh)
        {
            _step--;
            Settle(true);
        }
        else if (_calm > 20) (_risen, _patience) = (false, 4);
    }

    private bool _risen;

    private void Settle(bool risen) => (_seen, _late, _calm, _risen) = (0, 0, 0, risen);

    /// <summary>Starts again with everything drawn.</summary>
    public void Reset()
    {
        (_step, _patience) = (0, 4);
        Settle(false);
    }
}
