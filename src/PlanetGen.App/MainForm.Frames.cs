using System.Diagnostics;
using System.Runtime.InteropServices;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>
/// The world goes by pictures: for every one, the keys, the mouse and the clock each take one step, and then it is
/// drawn. They used to have timers of their own, and then half of all pictures showed the camera where it had been
/// before, which looks like stuttering however fast they come.
/// </summary>
public sealed partial class MainForm
{
    private long _framedAt = Stopwatch.GetTimestamp();
    private double _span = 1.0 / 60, _owed;
    private bool _ran, _moved;
    private bool _wordsStale;
    private int _pictures;
    private double _perSecond;   // pictures; 0 while they are only made when something changes
    private readonly Stopwatch _wordsAge = Stopwatch.StartNew();

    /// <summary>
    /// Only what this loop does not get to: while a window is dragged or a dialog is open Windows runs a loop of its
    /// own, and only timers come through.
    /// </summary>
    private readonly System.Windows.Forms.Timer _timeTimer = new() { Interval = 15 };

    /// <summary>Whether every picture differs from the last, so that they have to keep coming.</summary>
    private bool Lively
    {
        get
        {
            if (_planet is null || WindowState == FormWindowState.Minimized || !Visible) return false;
            if (_renderOptions.Projection == ProjectionKind.Surface && Preparing is not null) return false;
            if (_camera.Moving || MovementActive || _fpsLook || _turnX != 0 || _turnY != 0) return true;
            return _renderOptions.Projection == ProjectionKind.Surface ? _renderOptions.ClockRunning || _aim != null
                 : _renderOptions.ClockRunning && _renderOptions.SunFromClock;
        }
    }

    private void StartFrames()
    {
        Application.Idle += OnIdle;
        _timeTimer.Tick += (_, _) => { if (!_canvas.IsGpuAccelerated || Stopwatch.GetElapsedTime(_framedAt).TotalMilliseconds > 45) Frame(); };
        _timeTimer.Start();
    }

    private void StopFrames()
    {
        Application.Idle -= OnIdle;
        _timeTimer.Dispose();
    }

    private void OnIdle(object? sender, EventArgs e)
    {
        while (_canvas.IsGpuAccelerated && !IsDisposed && Lively && !PeekMessage(out _, IntPtr.Zero, 0, 0, 0)) Frame();
    }

    /// <summary>One step of everything that moves, and a picture of it.</summary>
    private void Frame()
    {
        double since = Stopwatch.GetElapsedTime(_framedAt).TotalSeconds;
        _framedAt = Stopwatch.GetTimestamp();
        bool lively = Lively, preparing = _renderOptions.Projection == ProjectionKind.Surface && Preparing is not null;
        double dt = lively && _ran ? Even(since) : Math.Min(since, lively ? _span : 0.1);
        _ran = lively;

        // Time waits for the picture: the maps are made for this very moment.
        if (_planet is not null && !preparing)
        {
            Steer(dt);
            PassTime(dt);
        }
        Words();
        if (!lively)
        {
            if (preparing) _canvas.Invalidate();
            return;
        }
        if (_canvas is not GpuSkiaCanvas canvas) { InvalidateRender(); return; }
        canvas.DrawPaced();
        _pictures++;
        if (_adaptiveScaling && _ran && _glTerrain is { } terrain && _renderOptions.Projection == ProjectionKind.Surface)
            _sharpness.Saw(terrain.CardMs, terrain.CardKnown, since, 1 / RefreshRate);
    }

    /// <summary>
    /// How long the next picture will be up, seconds. A picture is shown for as long as the screen takes, whatever a
    /// stopwatch says about when it was begun, and steps that follow the stopwatch tremble. So these are all but equal,
    /// and what is owed is made good a little at a time. After a halt the world goes on from where it was.
    /// </summary>
    private double Even(double since)
    {
        since = Math.Min(since, 0.1);
        _span += (since - _span) * 0.08;
        _owed = Math.Clamp(_owed + since - _span, -0.1, 0.1);
        double more = _owed * 0.06;
        _owed -= more;
        return Math.Max(0, _span + more);
    }

    /// <summary>Whatever keys and mouse ask for.</summary>
    private void Steer(double dt)
    {
        LookAround(dt);
        int Held(Keys key) => _moveKeys.Contains(key) ? 1 : 0;
        _camera.DeepestDive = _glTerrain?.DeepestDive ?? 0;
        _camera.ChosenHeight = _glTerrain?.ChosenHeight ?? 0;
        if (_glTerrain is { } drawn) drawn.FollowsGround = _following;
        bool moved = _camera.Step(Held(Keys.D) - Held(Keys.A), Held(Keys.W) - Held(Keys.S), Held(Keys.E) - Held(Keys.Q), (ModifierKeys & Keys.Shift) != 0, dt, _renderOptions);
        if (_moved && !moved) InvalidateRender(); // Sharp again, now that it stands still.
        _moved = moved;
        if (!moved) return;
        _wordsStale = true;
        _refine.Stop();
        _previewDirty = _fullDirty = true;
    }

    private double _rate;

    /// <summary>How often the screen that the window is on shows a picture, Hz.</summary>
    private double RefreshRate
    {
        get
        {
            if (_rate > 0) return _rate;
            using Graphics g = CreateGraphics();
            IntPtr context = g.GetHdc();
            int hz = GetDeviceCaps(context, 116 /* VREFRESH */);
            g.ReleaseHdc(context);
            return _rate = hz > 1 ? Math.Clamp(hz, 30, 500) : 60;
        }
    }

    protected override void OnMove(EventArgs e)
    {
        _rate = 0; // It may be on another screen now.
        base.OnMove(e);
    }

    private double _turnX, _turnY;

    /// <summary>
    /// Takes what the mouse has done since the last picture. It reports in steps of its own that do not go with those
    /// of the screen, so it is spread out a little, over less than anybody would notice as lag.
    /// </summary>
    private void LookAround(double dt)
    {
        if (_fpsLook) Turned();
        if (_turnX == 0 && _turnY == 0) return;
        double share = 1 - Math.Exp(-dt / 0.016);
        if (Math.Abs(_turnX) + Math.Abs(_turnY) < 0.2) share = 1;
        bool looked = _camera.Look(_turnX * share, _turnY * share, _canvas.Size, _renderOptions);
        _turnX -= _turnX * share;
        _turnY -= _turnY * share;
        if (!looked) return;
        _wordsStale = true;
        _refine.Stop();
        _previewDirty = _fullDirty = true;
    }

    /// <summary>Collects how far the mouse went, and puts it back in the middle.</summary>
    private void Turned()
    {
        Point center = LookCenterScreen(), now = Cursor.Position;
        int dx = now.X - center.X, dy = now.Y - center.Y;
        if (dx == 0 && dy == 0) return;
        Cursor.Position = center;
        _dragged += Math.Abs(dx) + Math.Abs(dy);
        _turnX += dx;
        _turnY += dy;
    }

    private void PassTime(double dt)
    {
        if (!_renderOptions.ClockRunning)
        {
            // Paused means paused. Leaving the last delta in place let the foam field keep integrating against a
            // frozen wave field, so it crept to equilibrium instead of holding the instant it was stopped at.
            _waveDelta = 0;
            AimAtBeast(dt);
            return;
        }
        _waveSeconds += dt;
        _waveDelta = dt;
        // Also with the sun held still by hand: people go by the clock, not by the light.
        _renderOptions.WindClock(dt * _renderOptions.ClockSpeed / 3600.0);
        Follow();
        AimAtBeast(dt);
        RefreshCard();
        RefreshCrier();
        _wordsStale = true;
    }

    /// <summary>Four times a second is as often as anybody reads. Words and sliders cost more than they look.</summary>
    private void Words()
    {
        if (_wordsAge.ElapsedMilliseconds < 250) return;
        // Over a second or so, or the number jumps about too much to be read.
        double rate = _pictures / _wordsAge.Elapsed.TotalSeconds;
        _perSecond = _pictures < 2 ? 0 : _perSecond == 0 ? rate : _perSecond + (rate - _perSecond) * 0.3;
        _pictures = 0;
        _wordsAge.Restart();
        string planning = Planning();
        if (_planning.Text != planning) _planning.Text = planning;
        _planning.Visible = planning.Length > 0;
        if (_hint.Visible && Stopwatch.GetElapsedTime(_hintedAt).TotalSeconds > 4) _hint.Visible = false;
        if (!_wordsStale) return;
        _wordsStale = false;
        if (_fullScreen) return;
        _panel.RefreshAll();
        UpdateStatus();
    }

    /// <summary>Asks for a picture, unless the next one is on its way anyhow.</summary>
    private void AskForPicture()
    {
        if (!_canvas.IsGpuAccelerated || !Lively) _canvas.Invalidate();
    }

    // ---------------------------------------------------------------- full screen

    private bool _fullScreen;
    private FormBorderStyle _framed;
    private FormWindowState _sized;
    private Rectangle _placed;
    private Panel _sidebar = null!;
    private Label _hint = null!;
    private long _hintedAt;

    /// <summary>Nothing but the picture, on the screen that the window is on.</summary>
    private void ToggleFullScreen()
    {
        SuspendLayout();
        _fullScreen = !_fullScreen;
        if (_fullScreen)
        {
            (_framed, _sized) = (FormBorderStyle, WindowState);
            _placed = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            Rectangle screen = Screen.FromControl(this).Bounds;
            _sidebar.Visible = _status.Visible = false;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            Bounds = screen;
        }
        else
        {
            FormBorderStyle = _framed;
            Bounds = _placed;
            WindowState = _sized;
            _sidebar.Visible = _status.Visible = true;
        }
        ResumeLayout(true);
        if (_fullScreen)
        {
            _hint.Text = "F11 or Esc leaves full screen";
            _hint.Location = new Point((_canvas.Width - _hint.Width) / 2, 24);
            _hintedAt = Stopwatch.GetTimestamp();
        }
        _hint.Visible = _fullScreen;
        _wordsStale = true;
        _canvas.Focus();
        InvalidateRender();
    }

    private void BuildHint(Control host)
    {
        _hint = new Label
        {
            AutoSize = true, Visible = false, Padding = new Padding(12, 7, 12, 7), Font = new Font("Segoe UI", 10f),
            ForeColor = Color.FromArgb(226, 230, 240), BackColor = Color.FromArgb(28, 30, 38)
        };
        host.Controls.Add(_hint);
        _hint.BringToFront();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Window;
        public uint What;
        public UIntPtr W;
        public IntPtr L;
        public uint Time;
        public Point At;
        public uint Private;
    }

    [DllImport("gdi32.dll")]
    private static extern int GetDeviceCaps(IntPtr context, int index);

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
}
