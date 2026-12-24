using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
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
    private readonly HashSet<long> _cavesShown = new();
    private bool _seekingCave;

    private void BuildPlaces(ControlPanel p)
    {
        p.Section("Places");
        p.Choice("Show me", () => _sightKind, v => _sightKind = v, ListSights);
        _sightList = p.Picker(GoToChosen);
        p.Buttons(("Go", GoToChosen), ("Next", () => Step(1)), ("Anywhere", () => Step(Random.Shared.Next(1, 200))));
        p.Buttons(("Next cave", () => SeekCave(null)), ("Sea cave", () => SeekCave(CaveKind.SeaCave)));
        p.Buttons(("Morning", () => SetLocalHour(9)), ("Evening", () => SetLocalHour(18.2)), ("Night", () => SetLocalHour(22)));
        p.Check("Towns, roads, farms and rivers", () => _renderOptions.ShowWorkedLand, v => _renderOptions.ShowWorkedLand = v, InvalidateRender);
        p.Check("People, carts and ships", () => _renderOptions.ShowTraffic, v => _renderOptions.ShowTraffic = v, InvalidateRender);
    }

    /// <summary>Works out who lives where on a new planet. It takes a few seconds, so not on this thread.</summary>
    private void SurveySights()
    {
        if (_planet is not { } planet) return;
        int token = ++_sightsToken;
        _sights = null;
        ListSights();
        RenderOptions options = _renderOptions.Clone();
        Task.Run(() =>
        {
            SettledLand land = Inhabitants.LandFor(planet, options);
            return (land, Gazetteer.Of(planet, land));
        }).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (token != _sightsToken) return;
                if (task.IsFaulted)
                {
                    _status.Text = "No list of places: " + task.Exception?.GetBaseException().Message;
                    return;
                }
                (_sightsLand, _sights) = task.Result;
                ListSights();
            });
        });
    }

    private void ListSights()
    {
        _sightList.BeginUpdate();
        _sightList.Items.Clear();
        if (_sights is null) _sightList.Items.Add(_planet is null ? "" : "Asking around...");
        else if (_sights[_sightKind].Count == 0) _sightList.Items.Add("None on this planet");
        else foreach (Sight s in _sights[_sightKind]) _sightList.Items.Add($"{s.Name}: {s.Note}");
        _sightList.SelectedIndex = 0;
        _sightList.EndUpdate();
    }

    private void Step(int by)
    {
        if (_sights is null || _sights[_sightKind].Count == 0) return;
        _sightList.SelectedIndex = (_sightList.SelectedIndex + by) % _sights[_sightKind].Count;
        GoToChosen();
    }

    private void GoToChosen()
    {
        if (_sights is null || _planet is not { } planet) return;
        int i = _sightList.SelectedIndex;
        if (i < 0 || i >= _sights[_sightKind].Count) return;
        Sight sight = _sights[_sightKind][i];
        // Sliders that reshape the ground move the towns with it. If one has been touched, ask again.
        if (!ReferenceEquals(Inhabitants.Known(planet, _renderOptions), _sightsLand)) { SurveySights(); return; }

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
        if (_seekingCave || _planet is not { } planet) return;
        _seekingCave = true;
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

    /// <summary>
    /// Puts the camera somewhere else at the same time of day. With the clock left alone, half of all
    /// journeys would end in the dark.
    /// </summary>
    private void TravelTo(double latitude, double longitude)
    {
        double clock = _renderOptions.ClockHours + (_renderOptions.CameraLongitude - longitude) / 15;
        _renderOptions.ClockHours = clock - Math.Floor(clock / 24) * 24;
        (_renderOptions.CameraLatitude, _renderOptions.CameraLongitude) = (latitude, longitude);
    }

    private void SetLocalHour(double hour)
    {
        double clock = hour - _renderOptions.CameraLongitude / 15;
        _renderOptions.ClockHours = clock - Math.Floor(clock / 24) * 24;
        _renderOptions.SunFromClock = true;
        _panel.RefreshAll();
        InvalidateRender();
    }
}
