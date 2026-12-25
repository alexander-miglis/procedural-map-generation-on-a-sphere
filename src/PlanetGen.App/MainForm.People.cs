using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Core.Society.Warfare;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>Getting to know people: who that is, where they are off to, and what goes on in town.</summary>
public sealed partial class MainForm
{
    private readonly Panel _card = new() { Visible = false, BackColor = Color.FromArgb(24, 26, 34), Padding = new Padding(12, 10, 12, 10), Location = new Point(14, 14), Size = new Size(372, 300) };
    private readonly Label _cardTitle = new() { ForeColor = Color.FromArgb(240, 226, 192), Font = new Font("Segoe UI Semibold", 11f), AutoSize = true, MaximumSize = new Size(348, 0), Dock = DockStyle.Top };
    private readonly Label _cardText = new() { ForeColor = Color.FromArgb(206, 212, 224), Font = new Font("Segoe UI", 8.75f), AutoSize = true, MaximumSize = new Size(348, 0), Dock = DockStyle.Top, Padding = new Padding(0, 6, 0, 4) };
    private readonly DayList _cardDay = new() { Visible = false, Font = new Font("Segoe UI", 8.75f), Dock = DockStyle.Top, Height = 236 };
    private readonly Button _cardFollow = new() { Text = "Follow", Width = 84, Height = 26, FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(226, 230, 240), BackColor = Color.FromArgb(52, 56, 70) };
    private readonly Button _cardClose = new() { Text = "Close", Width = 84, Height = 26, FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(226, 230, 240), BackColor = Color.FromArgb(52, 56, 70) };

    /// <summary>Whose card is open, or 0; and whether the camera goes where they go.</summary>
    private long _known;
    private bool _following;
    private double _followedAt = double.NaN;
    private Hauler? _hauler;
    private DateTime _cardAt;

    private ListBox _crier = null!;
    private readonly List<Tiding> _news = new();
    private Task<IReadOnlyList<Tiding>>? _tidings;
    private IReadOnlyList<Tiding> _marches = [];
    private DateTime _cried;

    /// <summary>What the picture is still waiting for, in its corner.</summary>
    private readonly Label _planning = new()
    {
        Visible = false, AutoSize = true, Location = new Point(12, 12), Padding = new Padding(10, 6, 10, 6),
        BackColor = Color.FromArgb(24, 26, 34), ForeColor = Color.FromArgb(214, 220, 232), Font = new Font("Segoe UI", 9f)
    };

    /// <summary>A line of the town crier's.</summary>
    /// <param name="Look">What there is to look at from <paramref name="At"/>, or nothing for whatever is there.</param>
    private sealed record Tiding(double Hours, Vec3 At, string Text, Vec3? Look = null, bool Battle = false);

    /// <summary>How far the pointer has gone while the button was down. A click is a drag that went nowhere.</summary>
    private int _dragged;

    private void BuildCard(Control host)
    {
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, BackColor = Color.Transparent };
        buttons.Controls.Add(_cardFollow);
        buttons.Controls.Add(_cardClose);
        // Docked to the top, the last one added is uppermost.
        _card.Controls.Add(buttons);
        _card.Controls.Add(_cardDay);
        _cardDay.Click += (_, _) => { _cardDay.ClearSelected(); _canvas.Focus(); };
        _card.Controls.Add(_cardText);
        _card.Controls.Add(_cardTitle);
        _cardFollow.Click += (_, _) => { _following = !_following; _followedAt = double.NaN; _cardAt = default; RefreshCard(); _canvas.Focus(); };
        _cardClose.Click += (_, _) => { CloseCard(); _canvas.Focus(); };
        host.Controls.Add(_card);
        host.Controls.Add(_planning);
        _planning.BringToFront();
        _card.BringToFront();
    }

    private void BuildTownLife(ControlPanel p)
    {
        p.Section("People");
        p.Note("Click somebody in the street to see who they are,\nor a cart or a ship to see what it carries.");
        p.Buttons(("Anybody here", MeetSomebody), ("This town", ShowTown), ("Soldiers", SeekSoldiers));
        _crier = p.List(150, i => Attend(_news[i]));
        p.Note("What the town crier knows of: thieves, guards, soldiers.\nClick a line to be there just before it happens.");
    }

    private void CloseCard()
    {
        (_known, _hauler, _following) = (0, null, false);
        _card.Visible = false;
    }

    /// <summary>A click in the picture that was not a look around.</summary>
    private void OnClicked(Point at)
    {
        if (_renderOptions.Projection != ProjectionKind.Surface || _glTerrain is null || _canvas.Width == 0) return;
        double x = 2.0 * at.X / _canvas.Width - 1, y = 1 - 2.0 * at.Y / _canvas.Height;
        if (_glTerrain.Point(x, y) is not { } met) { if (!_following) CloseCard(); return; }
        if (met.Person is { } who) Meet(who.Who);
        else if (met.Animal is { } animal) ShowAnimal(animal);
        else
        {
            CloseCard();
            _hauler = met.Hauler;
            _cardAt = default;
            RefreshCard();
        }
    }

    private void Meet(long who)
    {
        CloseCard();
        _known = who;
        _cardAt = default;
        RefreshCard();
    }

    private void MeetSomebody()
    {
        if (_glTerrain?.People is not { Seen.Count: > 0 } people) { Say("Nobody about", "There is nobody out of doors near here just now."); return; }
        // Somebody near rather than somebody famous, and another one every time.
        var near = people.Seen.OrderBy(f => Geo.Meters(f.At, Under)).Take(40).ToList();
        Meet(near[Random.Shared.Next(near.Count)].Who);
    }

    private void Say(string title, string text, bool person = false, IReadOnlyList<(string Hour, string What)>? day = null, int at = 0)
    {
        if (_cardTitle.Text != title) _cardTitle.Text = title;
        if (_cardText.Text != text) _cardText.Text = text;
        if (day != null) _cardDay.Tell(day, at);
        _cardFollow.Visible = person;
        _cardFollow.Text = _following ? "Let go" : "Follow";
        int words = _cardTitle.Height + _cardText.Height + LogicalToDeviceUnits(54);
        if (day != null) _cardDay.Height = Math.Min(_cardDay.Whole, Math.Clamp(_canvas.Height - words - 40, LogicalToDeviceUnits(80), LogicalToDeviceUnits(260)));
        _cardDay.Visible = day != null;
        _card.Height = words + (day != null ? _cardDay.Height : 0);
        _card.Visible = true;
    }

    /// <summary>Brings the open card up to date, twice a second at most.</summary>
    private void RefreshCard()
    {
        if ((_known == 0 && _hauler == null) || (DateTime.UtcNow - _cardAt).TotalSeconds < 0.5) return;
        _cardAt = DateTime.UtcNow;
        if (_hauler is { } h) { ShowCargo(h); return; }
        if (_glTerrain?.People is { } about && about.Soldiers.Campaigns.Who(_known) is { } soldier) { ShowSoldier(about, soldier); return; }
        if (_glTerrain?.People?.HomeOf(_known) is not { } home || home.Life.Who(_known, Now) is not { } p) return;
        double hour = WorldTime.HourOf(Now.Local(home.Middle));
        // The day begins at three, so what is before that is still to come.
        double Since(double h) => (h + 21) % 24;
        int at = p.Today.Count - 1;
        while (at > 0 && Since(p.Today[at].Hour) > Since(hour) + 0.01) at--;
        var day = p.Today.Select(d => (Clock(d.Hour), Capital(d.What))).ToList();
        string trade = p.Trade is "child" ? "" : ", " + p.Trade;
        Say($"{p.Name}, {p.Age}{trade}",
            $"{Capital(p.Now)}.\n\n{Capital(p.Nature)}. {Capital(p.Home)}.\nFamily: {p.Kin}.\n{Capital(p.Week)}.\n\nToday, {day.Count} things to do", true, day, at);
    }

    private void ShowSoldier(PeopleScene about, Soldier s)
    {
        string realm = _sightsLand is { } land && s.Realm >= 0 && s.Realm < land.People.Realms.Count ? $" in the service of {land.People.Realms[s.Realm].Name}" : "";
        string doing = about.Find(_known) is { } seen && about.Soldiers.OperationOf(seen.Place) is { } op ? $"\n\n{op.Title}\n{op.Report(Now)}" : "\n\nOut of sight.";
        Say($"{s.Name}, {s.Age}, {s.Rank}", $"Of {s.Company}, from {s.Town}{realm}.\n\n{Capital(s.Temper)}{doing}", true);
    }

    private static string Clock(double hour) => $"{(int)hour % 24:00}:{(int)(hour % 1 * 60):00}";
    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private void ShowCargo(Hauler h)
    {
        if (_sightsLand is not { } land) return;
        if (TradeNetwork.Known(land) is not { } trade) { Say("On the road", "Asking what they carry..."); Task.Run(() => TradeNetwork.Of(land)); return; }
        TradeLoad load = h.Sea ? trade.CargoAtSea(h.Way, h.Number, h.Outward) : trade.CargoOn(h.Way, h.Number, h.Outward);
        var towns = land.People.Settlements;
        string what = load.Laden ? $"{Capital(Wares.Of(load.Good).Name)} from {towns[load.From].Name}, to be sold in {towns[load.To].Name}." : $"Nothing aboard, bound for {towns[load.To].Name}.";
        Say(trade.Describe(load), $"{what}\n{(h.Sea ? "Master" : "Carrier")}: {load.Merchant}, of {towns[load.Home].Name}.");
    }

    private void ShowTown()
    {
        CloseCard();
        if (_sightsLand is not { } land) { Say("About this town", "Still asking around. Try again in a moment."); return; }
        Settlement s = land.People.Settlements.MinBy(t => Geo.Meters(t.Position, Under))!;
        double away = Geo.Meters(s.Position, Under);
        Say(s.Name, "Asking at the market...");
        Task.Run(() =>
        {
            TradeNetwork trade = TradeNetwork.Of(land);
            var flows = trade.Flows(s.Id).OrderByDescending(f => f.Worth).Take(4).Select(f => "   " + trade.Describe(f));
            return trade.Describe(s.Id) + (flows.Any() ? "\n\nTrade\n" + string.Join("\n", flows) : "");
        }).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated || !task.IsCompletedSuccessfully) return;
            BeginInvoke(() =>
            {
                if (_known != 0 || _hauler != null || !_card.Visible) return;
                string far = away > 3000 ? $"The nearest town, {away / 1000:0} km from here.\n" : "";
                Say(s.Name, $"{far}{(s.Rank == SettlementRank.Capital ? "Capital" : s.Rank.ToString())} of {land.People.Realms[s.Realm].Name}, {s.Population:N0} people, {s.Culture}" +
                            $"{(s.IsPort ? ", a port" : s.OnRiver ? ", on a river" : "")}.\n\n{task.Result}");
            });
        });
    }

    /// <summary>Goes along with whoever is being followed, a few steps behind the way the camera looks.</summary>
    private void Follow()
    {
        if (!_following || _known == 0 || _glTerrain?.People is not { } people) return;
        if ((people.HomeOf(_known)?.Life.Find(_known, Now) ?? people.Find(_known)?.Who) is not { } f) return;
        if (MovementActive) { _following = false; _cardAt = default; RefreshCard(); return; }
        _renderOptions.EyeHeightMeters = Math.Clamp(_renderOptions.EyeHeightMeters, 1.7, 40);
        double back = 3.2 + 1.6 * _renderOptions.EyeHeightMeters;
        if (double.IsNaN(_followedAt)) { _renderOptions.HeadingDegrees = f.Heading * 180 / Math.PI + 14; _renderOptions.PitchDegrees = -8; }
        _followedAt = Now.Hours;
        Vec3 at = Geo.Offset(f.At, _renderOptions.HeadingDegrees * Math.PI / 180 + Math.PI, back);
        _camera.Halt();
        (_renderOptions.CameraLatitude, _renderOptions.CameraLongitude) = (at.Latitude * 180 / Math.PI, at.Longitude * 180 / Math.PI);
    }

    /// <summary>What has gone on around here in the last hours, and what is about to.</summary>
    private void RefreshCrier()
    {
        if ((DateTime.UtcNow - _cried).TotalSeconds < 2) return;
        _cried = DateTime.UtcNow;
        if (_renderOptions.Projection != ProjectionKind.Surface || _glTerrain?.People is not { } people) return;
        WorldTime now = Now;
        // What soldiers are up to is a matter of working out whole campaigns, so that is asked aside.
        if (_tidings is { IsCompleted: true } told)
        {
            if (told.IsCompletedSuccessfully) _marches = told.Result;
            _tidings = null;
        }
        else if (_tidings == null && (DateTime.UtcNow - _marched).TotalSeconds > 12)
        {
            _marched = DateTime.UtcNow;
            Vec3 here = Under;
            _tidings = Task.Run(() => March(people.Soldiers.Campaigns, here, now, 2));
        }
        var news = people.Places.Where(t => t.Life.Place.Kind >= PlaceKind.Town).SelectMany(t => t.Life.Chronicle(now, 3, 14)).Select(n => new Tiding(n.Hours, n.At, n.Text))
                         .Concat(_marches.Where(m => m.Hours > now.Hours - 1)).OrderBy(n => n.Hours).Take(80).ToList();
        if (news.SequenceEqual(_news)) return;
        _news.Clear();
        _news.AddRange(news);
        _crier.BeginUpdate();
        int top = _crier.TopIndex, today = WorldTime.DayOf(now.Local(Under));
        _crier.Items.Clear();
        foreach (Tiding n in _news)
        {
            double local = n.Hours + n.At.Longitude * 12 / Math.PI;
            string day = WorldTime.DayOf(local) == today ? "" : WorldTime.WeekdayOf(WorldTime.DayOf(local)).ToString()[..3] + " ";
            _crier.Items.Add($"{day}{Clock(WorldTime.HourOf(local))}  {n.Text}");
        }
        if (_crier.Items.Count > 0) _crier.TopIndex = Math.Min(top, _crier.Items.Count - 1);
        _crier.EndUpdate();
    }

    private DateTime _marched;

    /// <summary>What soldiers will be doing about a place, and where to look to see it.</summary>
    private static IReadOnlyList<Tiding> March(Campaigns war, Vec3 here, WorldTime now, double days)
        => war.Coming(here, now, days).Select(n => new Tiding(n.Hours, n.At, n.Sentence, n.Battle ? n.Operation.At : n.Operation.Whereabouts(now with { Hours = n.Hours + 0.1 }), n.Battle)).ToArray();

    /// <summary>To the next thing soldiers do around here, or around the nearest town that has any. A battle before anything else.</summary>
    private void SeekSoldiers()
    {
        if (_sightsLand is not { } land) { Say("Soldiers", "Still asking around. Try again in a moment."); return; }
        CloseCard();
        Say("Soldiers", "Asking at the gate...");
        (Vec3 here, WorldTime now) = (Under, Now);
        Task.Run(() =>
        {
            Campaigns war = WarScene.Of(land);
            foreach (Settlement s in land.People.Settlements.Where(s => war.Companies(s).Count > 0).OrderBy(s => Geo.Meters(s.Position, here)).Take(6))
            {
                var coming = March(war, s.Position, now, 6).Where(t => t.Hours > now.Hours + 0.3).ToList();
                if ((coming.Find(t => t.Battle) ?? coming.FirstOrDefault()) is { } next) return next;
            }
            return null;
        }).ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (task.IsCompletedSuccessfully && task.Result is { } next) { Attend(next); Say("Soldiers", next.Text); }
                else Say("Soldiers", "All is quiet: nobody around here is under arms this week.");
            });
        });
    }

    /// <summary>To where something is about to happen, a little before it does.</summary>
    private void Attend(Tiding n)
    {
        CloseCard();
        // From a first floor window across the street, as it were; for soldiers, from where there is something to see.
        bool chosen = n.Look is { } field && Geo.Meters(field, n.At) > 8;
        Vec3 look = n.Look ?? n.At, from = chosen ? n.At : Geo.Offset(look, Geo.Hash((long)(n.Hours * 100), 3) * 2 * Math.PI, n.Battle ? 45 : n.Look != null ? 22 : 17);
        // Close enough to a battle to see faces, far enough from a camp to see over the captain's tent.
        if (chosen) from = (look + (n.At - look) * ((n.Battle ? 32 : 38) / Geo.Meters(look, n.At))).Normalized();
        Vec3.TangentFrame(from, out Vec3 east, out Vec3 north);
        Vec3 way = look - from;
        (_renderOptions.CameraLatitude, _renderOptions.CameraLongitude) = (from.Latitude * 180 / Math.PI, from.Longitude * 180 / Math.PI);
        _renderOptions.DiveMeters = 0;
        (_renderOptions.HeadingDegrees, _renderOptions.PitchDegrees, _renderOptions.EyeHeightMeters) = (Math.Atan2(way.Dot(east), way.Dot(north)) * 180 / Math.PI, n.Look == null ? -18 : -9, n.Look == null ? 6.5 : n.Battle ? 4.5 : 8);
        _renderOptions.WindClock(n.Hours - Now.Hours - 25 * Now.Pace);
        _panel.RefreshAll();
        InvalidateRender();
    }

    // ---------------------------------------------------------------- weather

    private void BuildWeather(ControlPanel p)
    {
        void Redraw() => InvalidateRender();
        WeatherOptions W() => _renderOptions.Weather;
        p.Section("Weather");
        p.Check("Clouds, rain, snow and lightning", () => W().Enabled, v => W().Enabled = v, Redraw);
        p.Choice("What it is doing", () => W().Kind, v => W().Kind = v, Redraw);
        p.Slider("How much of it", 0, 1, () => W().Strength, v => W().Strength = v, Redraw, "0.00");
        p.Slider("How fast it changes", 0, 20, () => W().Pace, v => W().Pace = v, Redraw, "0.0");
        p.Check("Wind and waves follow the weather", () => W().DrivesSea, v => W().DrivesSea = v, Redraw);
        p.Note("\"Climate\" is what the region and the season bring:\nfronts come and go, and winter turns rain to snow.");
    }

    /// <summary>The weather over the camera in a word or two, for the status line.</summary>
    private string WeatherWords()
    {
        if (_glTerrain?.WeatherHere is not { } s) return "";
        string sky = s.Strokes > 1 ? "thunderstorm" : s.Snow > 0.5 && s.Wind > 14 ? "snowstorm" : s.Snow > 0.15 ? "snow" : s.Rain > 0.55 ? "heavy rain" : s.Rain > 0.15 ? "rain"
            : s.Mist > 0.35 ? "fog" : s.Cover > 0.75 ? "overcast" : s.Cover > 0.35 ? "cloudy" : "clear";
        return $"   {sky}, wind {s.Wind:0} m/s";
    }
}
