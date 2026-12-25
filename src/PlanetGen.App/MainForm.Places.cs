using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Caves;

namespace PlanetGen.App;

/// <summary>The list of places, and going to one.</summary>
public sealed partial class MainForm
{
    private IReadOnlyDictionary<SightKind, IReadOnlyList<Sight>>? _sights;
    private SettledLand? _sightsLand;
    private SightKind _sightKind = SightKind.Cities;
    private ComboBox _sightList = null!;
    private int _sightsToken;
    private bool _goWhenListed;

    /// <summary>
    /// Where the camera stood when a planet began that nobody has seen yet. If it still stands there when the
    /// cities are known, it goes to the largest: any other spot is most likely to be wilderness or open sea.
    /// </summary>
    private (double, double, double, double, double)? _arrivedAt;
    private (double, double, double, double, double) Standing
        => (_renderOptions.CameraLatitude, _renderOptions.CameraLongitude, HeightAsked, _renderOptions.HeadingDegrees, _renderOptions.PitchDegrees);
    /// <summary>The height over the ground as somebody set it. What it is by now changes with the ground that turns up below.</summary>
    private double HeightAsked => _glTerrain is { ChosenHeight: > 0 and var asked } ? asked : _renderOptions.EyeHeightMeters;
    private bool Bound => _goWhenListed || (_renderOptions.Projection == ProjectionKind.Surface && _arrivedAt == Standing);
    private readonly HashSet<long> _cavesShown = new();
    private bool _seekingCave;
    private readonly HashSet<long> _ruinsShown = new();
    private bool _tellingRuin;
    private int _ruinToken;

    private void BuildPlaces(ControlPanel p)
    {
        p.Section("Places");
        p.Choice("Show me", () => _sightKind, v => _sightKind = v, ListSights);
        _sightList = p.Picker(GoToChosen);
        p.Buttons(("Go", GoToChosen), ("Next", () => Step(1)), ("Anywhere", () => Step(Random.Shared.Next(1, 200))));
        p.Buttons(("Next cave", () => SeekCave(null)), ("Sea cave", () => SeekCave(CaveKind.SeaCave)), ("Next ruin", SeekRuin));
        p.Buttons(("Morning", () => SetLocalHour(9)), ("Evening", () => SetLocalHour(18.2)), ("Night", () => SetLocalHour(22)));
        p.Check("Towns, roads, farms and rivers", () => _renderOptions.ShowWorkedLand, v => _renderOptions.ShowWorkedLand = v, InvalidateRender);
        p.Check("People, carts and ships", () => _renderOptions.ShowTraffic, v => _renderOptions.ShowTraffic = v, InvalidateRender);
    }

    /// <summary>
    /// Tells the planners of rivers, towns and roads what is on the screen now. If that is something new
    /// they drop what they were doing, and the list of places is made again.
    /// </summary>
    private void WantLand()
    {
        if (_planet is { } planet && Inhabitants.Want(planet, _renderOptions)) SurveySights();
    }

    /// <summary>What is being waited for, in words, or an empty line.</summary>
    private string Planning()
    {
        if (_planet is null || Preparing is not null) return "";
        if (_renderOptions.Projection != ProjectionKind.Surface && _drawing is { IsCompleted: false }) return "Drawing the map of this planet...";
        if (Inhabitants.Busy is { } t) return $"Planning the rivers, towns and roads of this planet... {t.TotalSeconds:0} s" + (Bound ? $"\nThen on to {(_goWhenListed ? "the first on your list" : "its largest city")}." : "");
        return _renderOptions is { Projection: ProjectionKind.Surface, ShowWorkedLand: true } && _glTerrain is { BuildingGround: true }
            ? "Building what is around you..." : "";
    }

    /// <summary>Works out who lives where on a new planet. It takes ten seconds or more, so not on this thread.</summary>
    private void SurveySights()
    {
        if (_planet is not { } planet) return;
        int token = ++_sightsToken;
        (_sights, _sightsLand) = (null, null);
        ListSights();
        // Yesterday's news, and from another world.
        (_tidings, _marches) = (null, []);
        _news.Clear();
        _crier.Items.Clear();
        RenderOptions options = _renderOptions.Clone();
        // After the maps: those hold up the first picture, this only a list.
        (_sheets as Task ?? Task.CompletedTask).ContinueWith(_ =>
        {
            SettledLand land = Inhabitants.LandFor(planet, options);
            return (land, Gazetteer.Of(planet, land));
        }, TaskScheduler.Default).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                // Dropped for something newer, which makes a list of its own.
                if (token != _sightsToken) return;
                if (task.IsFaulted)
                {
                    _status.Text = "No list of places: " + task.Exception?.GetBaseException().Message;
                    return;
                }
                (_sightsLand, _sights) = task.Result;
                ListSights();
                // The maps have been drawn without the towns until now.
                if (_renderOptions.Projection != ProjectionKind.Surface) InvalidateRender();
                if (Bound) GoToChosen();
                _arrivedAt = null;
            });
        });
    }

    private void ListSights()
    {
        _sightList.BeginUpdate();
        _sightList.Items.Clear();
        if (_sights is null) _sightList.Items.Add(_planet is null ? "" : "Being planned, one moment...");
        else if (_sights[_sightKind].Count == 0) _sightList.Items.Add("None on this planet");
        else foreach (Sight s in _sights[_sightKind]) _sightList.Items.Add($"{s.Name}: {s.Note}");
        _sightList.SelectedIndex = 0;
        _sightList.EndUpdate();
    }

    private void Step(int by)
    {
        _goWhenListed = _sights is null;
        if (_sights is null || _sights[_sightKind].Count == 0) return;
        _sightList.SelectedIndex = (_sightList.SelectedIndex + by) % _sights[_sightKind].Count;
        GoToChosen();
    }

    private void GoToChosen()
    {
        // Asked too early: then it is the first on the list, as soon as there is one.
        _goWhenListed = _sights is null;
        if (_sights is null || _planet is null) return;
        int i = _sightList.SelectedIndex;
        if (i < 0 || i >= _sights[_sightKind].Count) return;
        Sight sight = _sights[_sightKind][i];
        Vantage v = Gazetteer.From(sight, _sightsLand!.Ground);
        _renderOptions.Projection = ProjectionKind.Surface;
        TravelTo(v.Latitude, v.Longitude);
        (_renderOptions.HeadingDegrees, _renderOptions.PitchDegrees) = (v.Heading, v.Pitch);
        _renderOptions.EyeHeightMeters = Math.Clamp(v.Eye, 2, 50_000);
        _panel.RefreshAll();
        InvalidateRender();
        UpdateStatus();
    }

    /// <summary>
    /// Goes to the nearest cave not shown yet. Caves are found by looking at the drawn ground, which
    /// happens a little with every frame, so frames have to keep coming while this waits.
    /// </summary>
    private async void SeekCave(CaveKind? kind)
    {
        if ((_seekingCave && !_tellingRuin) || _planet is not { } planet) return;
        _seekingCave = true;
        _tellingRuin = false;
        _ruinToken++;
        try
        {
            if (_renderOptions.Projection != ProjectionKind.Surface)
            {
                _renderOptions.Projection = ProjectionKind.Surface;
                _panel.RefreshAll();
                InvalidateRender();
            }
            _renderOptions.ShowCaves = true;
            Vec3 here = Vec3.FromLatLon(_renderOptions.CameraLatitude * Math.PI / 180, _renderOptions.CameraLongitude * Math.PI / 180);
            Task<Cave?>? search = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (search is not { IsCompleted: true })
            {
                if (IsDisposed || !ReferenceEquals(planet, _planet)) return;
                if (_glTerrainFailed || clock.Elapsed.TotalSeconds > 90) break;
                if (_glTerrain?.Caves is { } caves) search ??= caves.Nearest(here, kind, c => !_cavesShown.Contains(c.Id));
                _status.Text = $"Looking for a cave... {clock.Elapsed.TotalSeconds:0} s";
                _canvas.Invalidate();
                await Task.Delay(40);
            }
            if (search is not { IsCompletedSuccessfully: true, Result: { } cave })
            {
                _status.Text = "No more caves of that kind near here.";
                await Task.Delay(2500);
                return;
            }
            _cavesShown.Add(cave.Id);
            // A little to one side of the way in, looking at the mouth.
            Vec3 from = Geo.Offset(cave.Mouth, cave.Heading + Math.PI + 0.25, 26);
            TravelTo(from.Latitude * 180 / Math.PI, from.Longitude * 180 / Math.PI);
            (_renderOptions.HeadingDegrees, _renderOptions.PitchDegrees) = (cave.HeadingDegrees + 14, cave.Kind == CaveKind.Sinkhole ? -14 : 2);
            _renderOptions.EyeHeightMeters = cave.Kind == CaveKind.Sinkhole ? 9 : 3;
            _panel.RefreshAll();
            InvalidateRender();
        }
        catch (Exception e)
        {
            _status.Text = "No cave: " + e.GetBaseException().Message;
            await Task.Delay(2500);
        }
        finally
        {
            _seekingCave = false;
            if (!IsDisposed) UpdateStatus();
        }
    }

    /// <summary>Goes to the nearest ruin not shown yet, and says for a while what it is.</summary>
    private async void SeekRuin()
    {
        if ((_seekingCave && !_tellingRuin) || _planet is not { } planet) return;
        int token = ++_ruinToken;
        // The line at the bottom is ours for as long as this is set.
        _seekingCave = true;
        _tellingRuin = false;
        try
        {
            _status.Text = "Asking after ruins...";
            RenderOptions options = _renderOptions.Clone();
            Vec3 here = Vec3.FromLatLon(options.CameraLatitude * Math.PI / 180, options.CameraLongitude * Math.PI / 180);
            var (site, view) = await Task.Run(() =>
            {
                SettledLand land = Inhabitants.LandFor(planet, options);
                if (land.Ruins.Nearest(here, r => !_ruinsShown.Contains(r.Id)) is not { } ruin) return ((RuinSite?)null, default(Vantage));
                // From before the gate, a little to one side, and high enough to see over the wall.
                double away = ruin.Extent * 1.5 + 40;
                return (ruin, Gazetteer.From(new Sight(SightKind.Towns, ruin.Name, ruin.Note, ruin.At, ruin.Facing + 0.35, away, 3 + away * 0.2, 5), land.Ground));
            });
            if (IsDisposed || !ReferenceEquals(planet, _planet)) return;
            _tellingRuin = true;
            if (site == null) _status.Text = "No more ruins near here.";
            else
            {
                _ruinsShown.Add(site.Id);
                _renderOptions.Projection = ProjectionKind.Surface;
                _renderOptions.ShowWorkedLand = true;
                TravelTo(view.Latitude, view.Longitude);
                (_renderOptions.HeadingDegrees, _renderOptions.PitchDegrees) = (view.Heading, view.Pitch);
                _renderOptions.EyeHeightMeters = Math.Clamp(view.Eye, 2, 50_000);
                _panel.RefreshAll();
                InvalidateRender();
                _status.Text = $"{site.Name}: {site.Note}";
            }
            await Task.Delay(8000);
        }
        catch (Exception e)
        {
            _tellingRuin = true;
            _status.Text = "No ruins: " + e.GetBaseException().Message;
            await Task.Delay(2500);
        }
        finally
        {
            // Unless the next one has been asked for in the meantime.
            if (token == _ruinToken)
            {
                _tellingRuin = _seekingCave = false;
                if (!IsDisposed) UpdateStatus();
            }
        }
    }

    /// <summary>
    /// Puts the camera somewhere else at the same time of day. With the clock left alone, half of all
    /// journeys would end in the dark.
    /// </summary>
    private void TravelTo(double latitude, double longitude)
    {
        _renderOptions.WindClock((_renderOptions.CameraLongitude - longitude) / 15);
        _camera.Halt();
        _glTerrain?.PutDown();
        (_renderOptions.CameraLatitude, _renderOptions.CameraLongitude) = (latitude, longitude);
        _renderOptions.DiveMeters = 0;
    }

    private WorldTime Now => WorldTime.Of(_renderOptions.ClockDay, _renderOptions.ClockHours, _renderOptions.ClockSpeed);

    /// <summary>The point under the camera.</summary>
    private Vec3 Under => Vec3.FromLatLon(_renderOptions.CameraLatitude * Math.PI / 180, _renderOptions.CameraLongitude * Math.PI / 180);

    /// <summary>What the clock and the calendar say where the camera is.</summary>
    private string LocalTime()
    {
        double local = Now.Local(Under), hour = WorldTime.HourOf(local);
        // The northern year begins with spring; the southern one is half a year out.
        double year = _renderOptions.Season + (_renderOptions.CameraLatitude < 0 ? 0.5 : 0);
        string season = Math.Abs(_renderOptions.CameraLatitude) < 15 ? "" : ", " + new[] { "spring", "summer", "autumn", "winter" }[(int)(year * 4) % 4];
        return $"{WorldTime.WeekdayOf(WorldTime.DayOf(local))} {(int)hour:00}:{(int)(hour % 1 * 60):00}{season}";
    }

    private void SetLocalHour(double hour)
    {
        _renderOptions.WindClock(hour - WorldTime.HourOf(Now.Local(Under)));
        _renderOptions.SunFromClock = true;
        _panel.RefreshAll();
        InvalidateRender();
    }
}
