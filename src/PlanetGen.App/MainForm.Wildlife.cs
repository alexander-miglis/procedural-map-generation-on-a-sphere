using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Wildlife;

namespace PlanetGen.App;

/// <summary>Going to see the animals, and going under water.</summary>
public sealed partial class MainForm
{
    private enum Beasts { OnLand, Birds, CoastAndReef, OpenSea, WhalesAndSeals, DeepSea }

    private Beasts _beasts = Beasts.OnLand;
    private ComboBox _beastList = null!;
    private IReadOnlyList<Habit> _beastsListed = [];
    /// <summary>What was looked for last and from where it was found, so that the next one is another one.</summary>
    private (object What, Vec3 At)? _sought;
    private CancellationTokenSource? _seeking;
    /// <summary>Who is to be looked at, from when they are seen until so many seconds later.</summary>
    private Habit? _aim;
    private double _aimed, _awaited;
    private int _missed;

    private void BuildWildlife(ControlPanel p)
    {
        p.Section("Animals and the sea");
        p.Choice("Animals", () => _beasts, v => _beasts = v, ListBeasts);
        _beastList = p.Picker(SeekBeast);
        p.Buttons(("Take me there", SeekBeast), ("Another kind", () => { StepBeast(Random.Shared.Next(1, 100)); SeekBeast(); }));
        p.Note("Click an animal to read about it.");
        p.Buttons(("Dive here", Dive), ("Come up", Surface));
        p.Buttons(("Coral reef", () => SeekGarden(SeaGarden.Reef, "a coral reef")), ("Kelp forest", () => SeekGarden(SeaGarden.Kelp, "a forest of kelp")), ("Shipwreck", () => SeekGarden(SeaGarden.Wreck, "a wreck")));
        p.Buttons(("Open sea", () => SeekKind(Ecology.Of(Species.Sardine, Way.Shoal))), ("Hot springs", () => SeekGarden(SeaGarden.Vents, "hot springs")), ("Whale bones", () => SeekGarden(SeaGarden.Bones, "the bones of a whale")));
        p.Note("Over the sea, go down with Q or the wheel to dive.\nUnder water W swims the way you look, E goes up\nand Q goes down. In the dark a lamp comes on.");
        p.Check("Wild animals", () => _renderOptions.ShowWildlife, v => _renderOptions.ShowWildlife = v, InvalidateRender);
        ListBeasts();
    }

    /// <summary>
    /// Turns to the animals somebody was taken to. Where they are was worked out a moment before the ground there was drawn,
    /// and they do not wait: so it is where they are drawn that counts, until the first few seconds are over.
    /// </summary>
    private void AimAtBeast(double dt)
    {
        if (_aim is not { } wanted) return;
        if (MovementActive || _camera.Dragging || _fpsLook || _renderOptions.Projection != ProjectionKind.Surface || _aimed > 4) { _aim = null; return; }
        if (_glTerrain is not { } terrain) return;
        if (terrain.Wildlife?.Towards(wanted, Under) is not { } way)
        {
            if (_aimed > 0) _aimed += dt;
            else if (!terrain.BuildingGround && (_awaited += dt) > 4)
            {
                // The search knows nothing of what people have built. Where they have taken the land, it is on to the next.
                _aim = null;
                if (++_missed < 4) SeekKind(wanted, true);
            }
            return;
        }
        // At once the first time, and then gently.
        double share = _aimed == 0 ? 1 : 1 - Math.Exp(-3 * dt);
        _renderOptions.HeadingDegrees = Math.IEEERemainder(_renderOptions.HeadingDegrees + share * Math.IEEERemainder(way.Heading - _renderOptions.HeadingDegrees, 360), 360);
        _renderOptions.PitchDegrees += share * (way.Pitch - _renderOptions.PitchDegrees);
        _aimed += Math.Max(dt, 1e-3);
    }

    private static Beasts SortOf(Habit h) => h.Kind switch
    {
        <= Species.Capybara or >= Species.Crocodile and <= Species.Viper => Beasts.OnLand,
        <= Species.Butterfly => Beasts.Birds,
        >= Species.Sardine and <= Species.LionsMane => Beasts.OpenSea,
        >= Species.Dolphin and <= Species.Walrus => Beasts.WhalesAndSeals,
        >= Species.Lanternfish and <= Species.DumboOctopus => Beasts.DeepSea,
        _ => Beasts.CoastAndReef
    };

    private void ListBeasts()
    {
        _beastsListed = Ecology.All.Where(h => SortOf(h) == _beasts).DistinctBy(h => h.Kind).OrderBy(h => h.Name).ToList();
        _beastList.BeginUpdate();
        _beastList.Items.Clear();
        foreach (Habit h in _beastsListed) _beastList.Items.Add(h.Name);
        _beastList.SelectedIndex = 0;
        _beastList.EndUpdate();
    }

    private void StepBeast(int by) => _beastList.SelectedIndex = (_beastList.SelectedIndex + by) % _beastsListed.Count;

    private void SeekBeast()
    {
        if (_beastList.SelectedIndex is >= 0 and var i && i < _beastsListed.Count) SeekKind(_beastsListed[i]);
    }

    private void SeekKind(Habit wanted) => SeekKind(wanted, false);

    private void SeekKind(Habit wanted, bool again)
    {
        if (!again) _missed = 0;
        // Up to where they are by the time one gets there.
        Seek(wanted, wanted.Name, (ground, from, nearest, stop) => WildlifeScene.Seek(ground, null, from, wanted, nearest, () => _waveSeconds + 0.4, stop), wanted.ByNight, wanted.Note);
    }

    private void SeekGarden(SeaGarden wanted, string name) => Seek(wanted, name, (ground, from, nearest, stop) =>
    {
        return SeabedScene.Seek(ground, from, wanted, Math.PI * Geo.Radius, nearest, stop) is { } at ? SeabedScene.Before(ground, at, wanted) : null;
    }, false, "");

    /// <summary>Goes to the nearest of something, once a thread of its own has found it.</summary>
    private async void Seek(object what, string name, Func<SurfaceQuery, Vec3, double, CancellationToken, Viewpoint?> find, bool night, string note)
    {
        if (_planet is not { } planet) return;
        _seeking?.Cancel();
        var stop = _seeking = new CancellationTokenSource();
        CloseCard();
        Say(Capital(name), "Looking for the nearest...");
        try
        {
            RenderOptions options = _renderOptions.Clone();
            Vec3 here = Under;
            // Asked for once more from the same spot, it has to be somewhere else.
            double nearest = _sought is { } last && last.What.Equals(what) && Geo.Meters(last.At, here) < 2000 ? 9000 : 0;
            SurfaceQuery? known = _glTerrain?.GroundOf(planet, options);
            Viewpoint? found = await Task.Run(() => find(known ?? new SurfaceQuery(planet, options, options.RiverThreshold), here, nearest, stop.Token), stop.Token);
            if (IsDisposed || stop.IsCancellationRequested || !ReferenceEquals(planet, _planet)) return;
            if (found is not { } v) { Say(Capital(name), "There seem to be none on this planet."); return; }
            _sought = (what, v.At);
            _renderOptions.Projection = ProjectionKind.Surface;
            _renderOptions.ShowWildlife = true;
            TravelTo(v.At.Latitude * 180 / Math.PI, v.At.Longitude * 180 / Math.PI);
            (_renderOptions.HeadingDegrees, _renderOptions.PitchDegrees, _renderOptions.SurfaceRollDegrees) = (v.Heading > 180 ? v.Heading - 360 : v.Heading, v.Pitch, 0);
            (_renderOptions.EyeHeightMeters, _renderOptions.DiveMeters) = (v.Eye, v.Dive);
            double hour = WorldTime.HourOf(Now.Local(v.At));
            if (night ? hour is > 5 and < 21 : hour is < 7.5 or > 17) SetLocalHour(night ? 22.5 : 10.5);
            (_aim, _aimed, _awaited) = (what as Habit, 0, 0);
            Say(Capital(name), note.Length > 0 ? note : v.Dive > 0 ? $"{v.Dive:0} m under the sea." : "");
            _canvas.Focus();
            _panel.RefreshAll();
            InvalidateRender();
            UpdateStatus();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (!IsDisposed) Say(Capital(name), "Not found: " + e.GetBaseException().Message); }
    }

    /// <summary>Under the surface where the camera is, or as near to that as there is water.</summary>
    private void Dive()
    {
        if (_renderOptions.Projection == ProjectionKind.Surface && _glTerrain is { DeepestDive: > 0 and var deepest })
        {
            _renderOptions.EyeHeightMeters = Math.Min(_renderOptions.EyeHeightMeters, 2);
            _renderOptions.DiveMeters = Math.Min(deepest, Math.Max(_renderOptions.DiveMeters, 4));
            if (_renderOptions.PitchDegrees < -40) _renderOptions.PitchDegrees = -12;
            CloseCard();
            _canvas.Focus();
            _panel.RefreshAll();
            InvalidateRender();
            return;
        }
        Seek("water", "The sea", (ground, from, _, stop) =>
        {
            foreach (SeaGarden g in (ReadOnlySpan<SeaGarden>)[SeaGarden.Meadow, SeaGarden.Reef, SeaGarden.Kelp, SeaGarden.ColdBottom, SeaGarden.SoftBottom])
                if (SeabedScene.Seek(ground, from, g, 400_000, 0, stop) is { } at) return SeabedScene.Before(ground, at, g);
            return null;
        }, false, "Under water W swims the way you look, E goes up and Q goes down.");
    }

    private void Surface()
    {
        _renderOptions.DiveMeters = 0;
        CloseCard();
        _canvas.Focus();
        InvalidateRender();
    }

    private void ShowAnimal(WildlifeScene.Met met)
    {
        CloseCard();
        Habit h = met.Habit;
        string doing = met.Motion switch
        {
            Motion.Feed => "feeding", Motion.Walk => "on the move", Motion.Run => "running for it", Motion.Lie => "resting", Motion.Fly => "on the wing", Motion.Glide => "riding the wind",
            Motion.Swim => h.Way == Way.Whale && met.Level > -1.5 ? "up for air" : "swimming", _ => "keeping a lookout"
        };
        string who = met.Individual == 3 ? "A young one, " : met.Individual == 1 && h.Kind <= Species.Butterfly ? "A male, " : "";
        string long_ = h.Length < 1 ? $"{h.Length * 100:0} cm" : $"{h.Length:0.#} m";
        string company = met.Company > 1 ? $", one of {met.Company}" : ", on its own";
        string depth = met.Level < -1.5 ? $"\n{-met.Level:0} m down" + (h.To > 0 && h.Way is not Way.Reef ? $"; they are found from {Math.Max(0, h.From):0} to {h.To:0} m." : ".") : "";
        Say(h.Name, $"{h.Note}\n\n{Capital(who + doing + company)}. Grown ones are {long_} long.{depth}");
    }
}
