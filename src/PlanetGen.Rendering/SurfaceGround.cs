using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering;

/// <summary>The drawn surface, as builders see it.</summary>
public sealed class SurfaceGround : IGround
{
    private readonly SurfaceQuery _surface;
    private readonly double _detailFrequency, _unitMeters;

    /// <summary>What it is read from, for those who also ask about the climate.</summary>
    public SurfaceQuery Surface => _surface;

    /// <summary>
    /// Set while a planet is being planned on this ground. All that planners do is look at the ground, so
    /// this stops them wherever they are.
    /// </summary>
    internal CancellationToken Stop { private get; set; }

    public SurfaceGround(Planet planet, RenderOptions options, SurfaceQuery? surface = null)
    {
        _surface = surface ?? new SurfaceQuery(planet, options, options.RiverThreshold);
        // Both as SurfaceQuery has them.
        _detailFrequency = Math.Max(4.0, Math.Sqrt(planet.RegionCount) / 2.0 * options.DetailFrequencyScale);
        _unitMeters = 9000.0 * Math.Clamp(options.SurfaceRelief, 0.25, 8);
    }

    public GroundPoint At(Vec3 direction, double detailMeters)
    {
        Stop.ThrowIfCancellationRequested();
        double octaves = Landforms.OctaveForCell(_detailFrequency, detailMeters) + 1;
        double elevation = _surface.ElevationAt(direction.Normalized(), octaves, out double coast, out double rocky);
        return new GroundPoint(elevation * _unitMeters, coast, rocky);
    }
}

/// <summary>What a plan of the rivers, towns and roads depends on besides the planet: everything that moves the ground, and how many settle on it.</summary>
public readonly record struct LandKey(double Frequency, double Amplitude, double Ridged, double Surface, double Mountains, double Cliffs, double Erosion,
                                      double Lowlands, double Rivers, double Settlements, double Roads, double SeaTrade)
{
    public static LandKey Of(RenderOptions o)
        => new(o.DetailFrequencyScale, o.DetailAmplitude, o.DetailRidged, o.SurfaceRelief, o.MountainRelief, o.CliffRelief, o.ErosionRelief,
               o.LowlandRelief, o.RiverThreshold, o.Civilization.SettlementDensity, o.Civilization.RoadDensity, o.Civilization.SeaTrade);
}

/// <summary>
/// The people and waters of the planet being drawn. Settling one takes ten seconds or more on every
/// processor there is, and every view wants the same answer, so it is worked out once and kept.
///
/// Whoever turns a slider or asks for the next planet makes the plan under way worthless. The window says
/// with <see cref="Want"/> what is on the screen; anything else is dropped where it stands, or it would all
/// be worked out one after another with the screen waiting for the last.
/// </summary>
public static class Inhabitants
{
    private sealed class Plan(Planet planet, LandKey key)
    {
        public readonly CancellationTokenSource Stop = new();
        public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        public Task<SettledLand> Work = null!;
        public bool Is(Planet other, LandKey otherKey) => ReferenceEquals(planet, other) && key == otherKey;
    }

    private static readonly object Gate = new();
    private static Plan? _plan;
    private static (Planet Planet, LandKey Key)? _wanted;

    /// <summary>How long the plan under way has taken so far, or null if there is none.</summary>
    public static TimeSpan? Busy
    {
        get { lock (Gate) return _plan is { Work.IsCompleted: false } p ? p.Clock.Elapsed : null; }
    }

    /// <summary>Says what is on the screen, and stops planning anything else. Until this is called nothing is ever stopped.</summary>
    /// <returns>True if that is not what it was.</returns>
    public static bool Want(Planet planet, RenderOptions options)
    {
        LandKey key = LandKey.Of(options);
        lock (Gate)
        {
            if (_wanted is { } w && ReferenceEquals(w.Planet, planet) && w.Key == key) return false;
            _wanted = (planet, key);
            if (_plan is { } p && !p.Is(planet, key))
            {
                p.Stop.Cancel();
                _plan = null;
            }
            return true;
        }
    }

    public static Civilization For(Planet planet, RenderOptions options) => LandFor(planet, options).People;

    /// <summary>The same as <see cref="LandFor"/> if it is at hand, and null rather than working it out.</summary>
    public static SettledLand? Known(Planet planet, RenderOptions options)
    {
        LandKey key = LandKey.Of(options);
        lock (Gate) return _plan is { Work.IsCompletedSuccessfully: true } p && p.Is(planet, key) ? p.Work.Result : null;
    }

    /// <summary>Works it out, or waits for whoever is doing so already.</summary>
    /// <exception cref="OperationCanceledException">Something else is wanted by now.</exception>
    public static SettledLand LandFor(Planet planet, RenderOptions options)
    {
        LandKey key = LandKey.Of(options);
        Plan plan;
        lock (Gate)
        {
            if (_plan is { } p && p.Is(planet, key)) plan = p;
            else
            {
                if (_wanted is { } w && !(ReferenceEquals(w.Planet, planet) && w.Key == key))
                    throw new OperationCanceledException("Something else is on the screen by now.");
                RenderOptions copy = options.Clone();
                _plan = plan = new Plan(planet, key);
                CancellationToken stop = plan.Stop.Token;
                // A thread of its own: those of the pool are needed for the work itself.
                plan.Work = Task.Factory.StartNew(() => Settle(planet, copy, stop), stop, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                plan.Work.ContinueWith(_ => { lock (Gate) if (_plan == plan) _plan = null; }, TaskContinuationOptions.NotOnRanToCompletion);
            }
        }
        return plan.Work.GetAwaiter().GetResult();
    }

    private static SettledLand Settle(Planet planet, RenderOptions options, CancellationToken stop)
    {
        try
        {
            var rivers = RiverGeometry.Smooth(planet.BuildRiverPolylines(options.RiverThreshold), planet.Options.Seed);
            var ground = new SurfaceGround(planet, options) { Stop = stop };
            var land = new SettledLand(planet, rivers, ground, options.Civilization);
            // From here on it is in use, and what is under way on it is no longer for us to stop.
            ground.Stop = default;
            return land;
        }
        catch (AggregateException) when (stop.IsCancellationRequested) { throw new OperationCanceledException(stop); }
    }
}
