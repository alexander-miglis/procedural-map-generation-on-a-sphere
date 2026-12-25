using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>The wild animals, and what grows on the sea floor.</summary>
public sealed partial class GlSurfaceRenderer
{
    private WildlifeScene? _wildlife;
    private SeabedScene? _seabed;

    /// <summary>Who lives around the camera, or null before anybody has looked.</summary>
    public WildlifeScene? Wildlife => _wildlife;

    public string WildlifeCensus => _wildlife is null ? "nobody looked" : $"{_wildlife.Census}, {_seabed?.Count ?? 0} things on the sea floor";

    /// <summary>From higher up than this there is nothing of them to be seen, metres.</summary>
    private const double WildlifeCeiling = 2200;

    /// <summary>Metres that can be seen through the sea, and how far down it is worth looking from above.</summary>
    private double ClearWater(double clarity) => _dive > 0 ? 36 + 48 * clarity : 42;

    /// <summary>Finds out who is around. False if there is nothing to draw yet, or nothing to be seen from here.</summary>
    private bool LookForWildlife(Planet planet, RenderOptions options, Vec3 position, double overGround)
    {
        if (!options.ShowWildlife || _caves?.Inside != null || _dive <= 0 && overGround > WildlifeCeiling) return false;
        if (Look(planet, options) is not { } ground) return false;
        _wildlife ??= new WildlifeScene();
        _seabed ??= new SeabedScene();
        double height = _dive > 0 ? 0 : overGround;
        _wildlife.LookAbout(ground, options.ShowWorkedLand ? _groundLayer?.Worked : null, position, height, _dive, WaitForGround);
        if (height < 45) _seabed.Sow(ground, position, _dive > 0 ? 66 : 42, WaitForGround);
        return true;
    }

    private void QueueWildlife(Vec3 position, double eyeLevel, double overGround, double seconds, double clarity)
    {
        double clear = ClearWater(clarity), height = _dive > 0 ? 0 : overGround;
        _wildlife!.Queue(_kit!, seconds, position, eyeLevel, height, _dive, _vapour!.Dark, clear, WaitForGround);
        if (height < 45) _seabed!.Queue(_kit!, seconds, position, Math.Min(clear, 66));
    }
}
