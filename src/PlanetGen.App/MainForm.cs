using PlanetGen.Core.Generation;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Society;
using PlanetGen.Rendering;
using SkiaSharp;

namespace PlanetGen.App;

public sealed partial class MainForm : Form
{
    private readonly SkiaCanvasBase _canvas;
    private readonly Label _status;
    private readonly System.Windows.Forms.Timer _debounce;
    private ControlPanel _panel = null!;

    private PlanetOptions _planetOptions = new();
    private RenderOptions _renderOptions = new();
    private Planet? _planet;

    private int _generationToken;
    private bool _generating;

    private readonly CameraController _camera = new();
    // Motion must not change what the world looks like. What the terrain *is* -- its octave count
    // and LOD -- is now fixed regardless of movement, so the only lever left is render resolution,
    // and that costs sharpness alone.
    //
    // Even that is held back until it is actually needed: at ordinary window sizes a full-detail
    // frame runs comfortably (~23 ms at 1600x900), so nothing changes at all when you move. It only
    // engages where full resolution genuinely cannot be interactive -- 4K fullscreen costs 138 ms
    // (7 fps) a frame, and no amount of care makes that feel like standing still. Turning this off
    // buys pixel-identical motion at whatever framerate the resolution implies.
    private bool _adaptiveScaling = true;
    private double _lastFullFrameMs;

    /// <summary>Frame budget that counts as interactive; above it, motion trades sharpness for it.</summary>
    private const double MotionBudgetMs = 28;

    /// <summary>
    /// Resolution scale to render at while the camera is moving. Returns 1 (no change whatsoever)
    /// unless a full-detail frame has actually been measured too slow. Cost scales with pixel
    /// count, hence the square root.
    /// </summary>
    private float MovementScale()
    {
        if (!_adaptiveScaling || _lastFullFrameMs <= MotionBudgetMs) return 1f;
        return (float)Math.Clamp(Math.Sqrt(MotionBudgetMs / _lastFullFrameMs), 0.5, 1.0);
    }

    // The world's time transport: one timer that, while playing, advances the day/night clock at
    // its multiplier, advances the wave field at nature's pace, and keeps frames coming. Pause
    // freezes the whole world -- sun, sea, everything time-based that gets added later. Wall-clock
    // deltas rather than tick counts, so a busy UI thread slows the frame rate but never time.
    private readonly System.Windows.Forms.Timer _timeTimer = new() { Interval = 16 };
    private readonly System.Diagnostics.Stopwatch _wordsAge = System.Diagnostics.Stopwatch.StartNew();
    private DateTime _timeLastTick = DateTime.UtcNow;

    /// <summary>
    /// The wave field's time axis, seconds. Deliberately NOT multiplied by the clock speed: the
    /// multiplier exists to watch the day pass, and water at 360x is a strobe, not a sea. Waves
    /// run at real time while playing (their own pace lives in Waves.SpeedScale) and freeze on
    /// pause with everything else.
    /// </summary>
    private double _waveSeconds;

    /// <summary>Seconds the sea advanced on the last tick: the foam field integrates over this.</summary>
    private double _waveDelta = 1.0 / 60.0;

    // WASD flythrough: keys held are applied every movement tick, speed scaled by eye height.
    private readonly HashSet<Keys> _moveKeys = new();
    private readonly System.Windows.Forms.Timer _moveTimer = new() { Interval = 16 };
    private long _movedAt;
    private bool MovementActive => _moveKeys.Count > 0;

    private GlSurfaceRenderer? _glTerrain;
    private string? _glTerrainError;
    private bool _glTerrainFailed;

    // What the surface view needs before its first frame and does not need this thread for.
    private Task<PlanetSheets>? _sheets;
    private Rehearsal? _rehearsal;
    private bool _rehearsed;

    /// <summary>What the surface view is waiting for, in words for whoever is waiting, or null.</summary>
    private string? Preparing
        => _canvas is not GpuSkiaCanvas || _glTerrainFailed ? null
         : _rehearsal is { Needed: true } r && !_rehearsed
            ? $"Getting your graphics card ready... {r.Seconds:0} s\nThis takes about half a minute, but only the first time and after a new driver."
         : (_rehearsal != null && !_rehearsed) || _sheets is { IsCompleted: false } ? "Drawing the maps of this planet..."
         : null;

    private int _exportSize = 2000;

    // Which moon the "Moons" sliders edit. When the index is past the list (fewer moons than the
    // selector allows) the sliders edit a detached placeholder, which changes nothing on screen.
    private int _moonSel;
    private static readonly MoonOptions ParkedMoon = new();
    private MoonOptions SelectedMoon
        => _moonSel < _renderOptions.Moons.Count ? _renderOptions.Moons[_moonSel] : ParkedMoon;

    /// <summary>Starts/stops the world's time. The panel and status line follow the state.</summary>
    private void TogglePlay()
    {
        _renderOptions.ClockRunning = !_renderOptions.ClockRunning;
        _timeLastTick = DateTime.UtcNow;
        _panel.RefreshAll();
        UpdateStatus();
        _canvas.Invalidate();
    }

    /// <summary>Scrubs the time of day by whole hours (the transport's step buttons).</summary>
    private void NudgeClock(double hours)
    {
        _renderOptions.WindClock(hours);
        _panel.RefreshAll();
        UpdateStatus();
        InvalidateRender();
    }

    /// <summary>Grows/shrinks the moon list; new moons arrive spread out and tinted differently.</summary>
    private void ResizeMoons(int count)
    {
        var moons = _renderOptions.Moons;
        while (moons.Count > count) moons.RemoveAt(moons.Count - 1);
        while (moons.Count < count)
        {
            int i = moons.Count;
            moons.Add(new MoonOptions
            {
                PhaseDegrees = (180 + i * 105) % 360,
                OrbitTiltDegrees = 5 + i * 9,
                DistanceKm = 96_100 * (1 + 0.6 * i),
                RadiusKm = 1737 * (i == 0 ? 1 : 0.55 + 0.3 * i),
                ColorR = i switch { 1 => 0.88, 2 => 0.72, 3 => 0.70, _ => 0.84 },
                ColorG = i switch { 1 => 0.80, 2 => 0.78, 3 => 0.62, _ => 0.84 },
                ColorB = i switch { 1 => 0.62, 2 => 0.86, 3 => 0.58, _ => 0.87 },
            });
        }
    }

    /// <summary>
    /// Points the surface camera at the selected moon. If the moon is below the horizon the clock
    /// winds to the hour it rides highest first, because a moon's phase is its position relative to
    /// the sun: a full moon at noon is on the far side of the planet, and no amount of looking
    /// around -- or climbing, since eye height barely moves anything that far away -- will find it.
    /// </summary>
    private void LookAtMoon()
    {
        int index = Math.Min(_moonSel, _renderOptions.Moons.Count - 1);
        if (index < 0) return;

        _renderOptions.Projection = ProjectionKind.Surface;
        double lat = _renderOptions.CameraLatitude, lon = _renderOptions.CameraLongitude;

        var (azimuth, altitude) = _renderOptions.MoonAt(index, lat, lon);
        if (!_renderOptions.AboveHorizon(altitude))
        {
            var (hour, highest) = _renderOptions.MoonHighest(index, lat, lon);
            if (highest > 0)
            {
                _renderOptions.ClockHours = hour;
                (azimuth, altitude) = _renderOptions.MoonAt(index, lat, lon);
            }
        }

        _renderOptions.HeadingDegrees = azimuth;
        _renderOptions.PitchDegrees = Math.Clamp(altitude, -85, RenderOptions.MaxPitchDegrees);
        _panel.RefreshAll();
        InvalidateRender();
    }

    // Frame cache. A 4K window is ten times the pixels of a windowed one, and drawing tens of
    // thousands of antialiased cells at that size takes far too long to do on every WM_PAINT.
    // Instead: keep the last full-resolution frame and just blit it for ordinary repaints, show a
    // cheap upscaled preview while the user is interacting, and compute the full-resolution frame
    // on a worker thread so the UI never blocks on it.
    private SKImage? _preview;
    private SKImage? _full;
    private bool _previewDirty = true;
    private bool _fullDirty = true;
    private int _fullToken;
    private bool _fullPending;
    private readonly System.Windows.Forms.Timer _refine;

    /// <summary>
    /// Longest edge of the interactive preview, chosen so its cost is roughly constant: frame time
    /// scales with pixel count, and cost per pixel rises with the number of cells covering it.
    /// A coarse planet gets a sharp preview, a 100k-cell one gets a soft but responsive one.
    /// </summary>
    private int PreviewMaxDimension
    {
        get
        {
            int regions = _planet?.RegionCount ?? _planetOptions.PointCount;
            double scaled = 1100 * Math.Sqrt(15000.0 / Math.Max(500, regions));
            return (int)Math.Clamp(scaled, 500, 1400);
        }
    }

    public MainForm()
    {
        Work.PutThisThreadFirst();
        Text = "PlanetGen -- procedural map generation on a sphere";
        MinimumSize = new Size(900, 620);
        Size = new Size(1500, 980);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(18, 20, 26);
        KeyPreview = true;

        _canvas = CreateCanvas();
        _canvas.Dock = DockStyle.Fill;

        // The surface view renders through raw GL when possible: the rasterised clipmap terrain,
        // erosion noise, shadows and atmosphere. Any failure disables the path for the session and
        // the Skia fallback takes over.
        if (_canvas is GpuSkiaCanvas gpuCanvas)
        {
            gpuCanvas.RawFrame = (gl, w, h) =>
            {
                if (_renderOptions.Projection != ProjectionKind.Surface || _planet is null || _glTerrainFailed || Preparing is not null)
                    return false;
                WantLand();
                try
                {
                    gpuCanvas.TakeOver();
                    _glTerrain ??= new GlSurfaceRenderer(gl);
                    if (_sheets is { IsCompletedSuccessfully: true }) _glTerrain.Prepared = _sheets.Result;
                    // The quality tier is NOT lowered while moving. Tiers used to set the octave
                    // cap, and the octave cap was the terrain's shape -- dropping 26 octaves to 12
                    // mid-stride swapped the landscape for a smoother one and swapped it back on
                    // release. The cached pyramid has since made the terrain tier-independent, but
                    // the rule stands: whatever is under the camera stays put while moving, and
                    // resolution scale is the only motion concession.
                    bool moving = _camera.Dragging || MovementActive;
                    float scale = moving ? MovementScale() : 1f;

                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    bool drawn = _glTerrain.Render(_planet, _renderOptions, w, h, scale, _waveSeconds, _waveDelta);
                    // GL is asynchronous, so without this the stopwatch would time command
                    // submission rather than the frame, and MovementScale would be deciding on a
                    // number several times too small.
                    gl.Finish();
                    double ms = clock.Elapsed.TotalMilliseconds;
                    RecordFrameTime(ms);
                    if (scale >= 0.999f) _lastFullFrameMs = ms;
                    if (_glTerrain.Prepared is { } used && drawn && used.Suits(_planet, _renderOptions.RiverThreshold))
                    {
                        // On the card by now.
                        (_glTerrain.Prepared, _sheets) = (null, null);
                        used.Dispose();
                    }
                    return drawn;
                }
                catch (Exception e)
                {
                    // The plain renderer takes over from here. Say so: it draws a much poorer picture.
                    _glTerrainFailed = true;
                    _glTerrainError = e.GetBaseException().Message.ReplaceLineEndings(" ");
                    BeginInvoke(UpdateStatus);
                    return false;
                }
            };
        }
        _canvas.PaintSurface += OnPaintSurface;
        _canvas.MouseDown += OnCanvasMouseDown;
        _canvas.MouseMove += OnCanvasMouseMove;
        _canvas.MouseUp += OnCanvasMouseUp;
        _canvas.MouseWheel += OnCanvasMouseWheel;
        _canvas.MouseEnter += (_, _) => _canvas.Focus();

        var canvasHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 26) };
        canvasHost.Controls.Add(_canvas);
        BuildCard(canvasHost);

        _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            ForeColor = Color.FromArgb(160, 168, 186),
            BackColor = Color.FromArgb(24, 26, 34),
            Font = new Font("Segoe UI", 8.25f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0),
            Text = "Starting..."
        };

        var sidebar = new Panel
        {
            Dock = DockStyle.Right,
            Width = 330,
            BackColor = Color.FromArgb(28, 30, 38)
        };

        Controls.Add(canvasHost);
        Controls.Add(_status);
        Controls.Add(sidebar);

        BuildControls(sidebar);

        _debounce = new System.Windows.Forms.Timer { Interval = 180 };
        _debounce.Tick += (_, _) => { _debounce.Stop(); StartGeneration(); };

        _refine = new System.Windows.Forms.Timer { Interval = 140 };
        _refine.Tick += (_, _) => { _refine.Stop(); StartFullRender(); };

        _timeTimer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            double dt = (now - _timeLastTick).TotalSeconds;
            _timeLastTick = now;
            // Four times a second is as often as anybody reads. Words and sliders cost more than they look.
            bool words = _wordsAge.ElapsedMilliseconds >= 250;
            if (words)
            {
                _wordsAge.Restart();
                string planning = Planning();
                if (_planning.Text != planning) _planning.Text = planning;
                _planning.Visible = planning.Length > 0;
            }
            if (!_renderOptions.ClockRunning)
            {
                // Paused means paused. Leaving the last delta in place let the foam field keep
                // integrating against a frozen wave field, so it crept to equilibrium and settled
                // instead of holding the instant it was stopped at.
                _waveDelta = 0;
                if (_aim != null)
                {
                    AimAtBeast(dt);
                    _canvas.Invalidate();
                }
                return;
            }
            if (_renderOptions.Projection == ProjectionKind.Surface && Preparing is not null)
            {
                // Time waits for the picture: the maps are made for this very moment.
                _canvas.Invalidate();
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
            if (words)
            {
                _panel.RefreshAll();
                UpdateStatus();
            }

            // The surface view animates (waves and sun); other projections only care when the
            // clock moves their lighting. GL redraws whole frames; the Skia paths cache and need
            // the caches marked stale.
            bool redraw = _renderOptions.Projection == ProjectionKind.Surface || _renderOptions.SunFromClock;
            if (!redraw) return;
            if (_canvas.IsGpuAccelerated) _canvas.Invalidate();
            else InvalidateRender();
        };
        _timeTimer.Start();

        _moveTimer.Tick += (_, _) =>
        {
            double right = (_moveKeys.Contains(Keys.D) ? 1 : 0) - (_moveKeys.Contains(Keys.A) ? 1 : 0);
            double forward = (_moveKeys.Contains(Keys.W) ? 1 : 0) - (_moveKeys.Contains(Keys.S) ? 1 : 0);
            bool sprint = (ModifierKeys & Keys.Shift) != 0;
            double rise = (_moveKeys.Contains(Keys.E) ? 1 : 0) - (_moveKeys.Contains(Keys.Q) ? 1 : 0);
            // The timer comes when it can, often half as often as it is asked to, so go by the clock.
            double since = System.Diagnostics.Stopwatch.GetElapsedTime(_movedAt).TotalSeconds, step = since < 0.15 ? since : _moveTimer.Interval / 1000.0;
            _movedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            _camera.DeepestDive = _glTerrain?.DeepestDive ?? 0;
            if (!(_camera.Nudge(right, forward, step, sprint, _renderOptions) | _camera.Rise(rise, step, sprint, _renderOptions))) return;

            _refine.Stop();
            _previewDirty = true;
            _fullDirty = true;
            UpdateStatus();
            _canvas.Invalidate();
        };
        KeyUp += OnKeyUp;

        KeyDown += OnKeyDown;
        Shown += (_, _) => { _arrivedAt = Standing; StartGeneration(); };
    }

    private static Planet? _probed;

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern void DisableProcessWindowsGhosting();

    /// <summary>
    /// Reports the backend this machine resolves to, and optionally times real frames at a given
    /// size so the GPU and CPU paths can be compared end to end.
    /// </summary>
    public static string ProbeBackend(int width = 0, int height = 0, int regions = 25000, int scalePercent = 100,
                                      bool surface = false, string? shotPath = null, double[]? camera = null)
    {
        // A window that answers nothing for five seconds is taken for hung and painted no more, and working
        // out who lives where takes longer.
        DisableProcessWindowsGhosting();
        using var host = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false };
        using var canvas = CreateCanvas();
        canvas.Dock = DockStyle.Fill;
        host.Controls.Add(canvas);

        var report = new System.Text.StringBuilder();
        report.AppendLine(canvas.Backend);
        report.AppendLine($"GPU accelerated: {canvas.IsGpuAccelerated}");

        if (width > 0 && height > 0)
        {
            host.ClientSize = new Size(width, height);
            host.Show();

            // camera = [seed, lat, lon, heading, pitch, eyeMeters], any prefix.
            int seed = camera?.Length > 0 ? (int)camera[0] : 7;
            if (_probed is not { } planet || planet.Options.PointCount != regions || planet.Options.Seed != seed)
                _probed = planet = Planet.Generate(new PlanetOptions { PointCount = regions, Seed = seed });
            // Slider-mode sun unless a clock hour is passed (camera[10]): golden frames must be a
            // function of nothing but their arguments.
            var options = new RenderOptions { SunFromClock = false };
            // Clear weather, or the pictures would show clouds instead of what is to be checked, and the
            // sea would do as the wind says and not as the arguments do. PLANETGEN_WEATHER=Rain asks for some.
            options.Weather.Enabled = Enum.TryParse(Environment.GetEnvironmentVariable("PLANETGEN_WEATHER"), out WeatherKind kind);
            options.Weather.Kind = kind;
            if (surface)
            {
                options.Projection = ProjectionKind.Surface;
                options.CameraLatitude = camera?.Length > 1 ? camera[1] : 33;
                options.CameraLongitude = camera?.Length > 2 ? camera[2] : 60;
                options.HeadingDegrees = camera?.Length > 3 ? camera[3] : -30;
                options.PitchDegrees = camera?.Length > 4 ? camera[4] : -6;
                options.EyeHeightMeters = camera?.Length > 5 ? camera[5] : 1200;
                if (camera?.Length > 6) options.Quality = (RenderQuality)Math.Clamp((int)camera[6], 0, 2);
            }

            // Optional 8th value: resolution scale, so the reduced-resolution path the app uses
            // while moving can be rendered head-to-head against the full one and checked for
            // terrain that shifts rather than merely softens.
            float probeScale = camera?.Length > 7 ? (float)Math.Clamp(camera[7], 0.05, 1.0) : 1f;

            // Optional 9th value: degrees of latitude to travel before capturing. The probe
            // otherwise renders every frame from one spot, which leaves the height pyramid''s
            // anchor sitting exactly on the camera -- the one configuration in which anchor-drift
            // bugs cannot appear. Walking first, then capturing, and comparing against a still
            // render of the same spot is what actually exercises a cache that moves with you.
            double probeWalk = camera?.Length > 8 ? camera[8] : 0.0;
            options.ShowLodLevels = camera?.Length > 9 && camera[9] > 0.5 && camera[9] < 1.5;
            options.ShowOceanDebug = camera?.Length > 9 && camera[9] > 1.5;

            // Optional 11th value: time of day in hours. Supplying it turns the day/night clock on,
            // so lighting driven by planet rotation can be captured headless.
            if (camera?.Length > 10)
            {
                options.SunFromClock = true;
                options.ClockHours = camera[10];
            }

            // Optional 12th-14th values: reshape the first moon (distance in 1000 km, phase in
            // degrees, reflectivity), so moonlit vantages can be rendered headless.
            if (camera?.Length > 11 && options.Moons.Count > 0)
            {
                options.Moons[0].DistanceKm = camera[11] * 1000;
                if (camera.Length > 12) options.Moons[0].PhaseDegrees = camera[12];
                if (camera.Length > 13) options.Moons[0].Reflectivity = camera[13];
            }

            // Optional 15th value: the wave field's time, seconds. Fixed (default 0) rather than
            // wall-clock, so probe frames are a pure function of their arguments.
            double waveTime = camera?.Length > 14 ? camera[14] : 0.0;
            // The sea advances a fixed step per rendered frame rather than off the wall clock, so
            // a probe frame is still a pure function of its arguments even though the foam field
            // carries state between frames.
            const double probeDt = 1.0 / 60.0;
            int probeFrame = 0;

            // Optional 16th/17th values: wind speed (m/s) and storm strength, so sea states can be
            // captured headless without a preset.
            if (camera?.Length > 15) options.Sea.WindSpeed = camera[15];
            if (camera?.Length > 16) options.Sea.StormStrength = camera[16];

            // Optional 18th value: seconds of ocean to simulate before capturing. The foam field
            // is a history, and the timing loop only runs half a second of it -- far less than the
            // ~10 s a swash cycle takes to lay foam down. Zero by default, so goldens are unchanged.
            double settleSeconds = camera?.Length > 17 ? camera[17] : 0.0;

            // Optional 19th value: hard octave cap for pyramid generation, for the parity bisect.
            int genOctaves = camera?.Length > 18 ? (int)camera[18] : 0;

            // Optional 20th value: metres under the sea.
            if (camera?.Length > 19) options.DiveMeters = camera[19];
            // Turns to the nearest of a kind of animal, as somebody taken there by the panel is.
            var aim = camera?.Length > 20 && camera[20] > 0 ? Rendering.Wildlife.Ecology.All.FirstOrDefault(h => (int)h.Kind == (int)camera[20] - 1 && (camera.Length < 22 || (int)h.Way == (int)camera[21])) : null;

            GlSurfaceRenderer? glTerrain = null;
            if (surface && canvas is GpuSkiaCanvas gpuCanvas)
            {
                gpuCanvas.RawFrame = (gl, w, h) =>
                {
                    try
                    {
                        gpuCanvas.TakeOver();
                        glTerrain ??= new GlSurfaceRenderer(gl) { WaitForGround = true, CheckHeights = Environment.GetEnvironmentVariable("PLANETGEN_PARITY") == "1" };
                        if (genOctaves > 0) glTerrain.GenerationOctaveCap = genOctaves;
                        return glTerrain.Render(planet, options, w, h, probeScale,
                                                waveTime + probeFrame++ * probeDt, probeDt);
                    }
                    catch (Exception ex)
                    {
                        report.AppendLine("GL terrain failed: " + ex.Message);
                        gpuCanvas.RawFrame = null;
                        return false;
                    }
                };
            }

            canvas.PaintSurface += (_, e) => PlanetRenderer.Render(e.Canvas, planet, options, e.Width, e.Height);

            // Warm up: shader compilation and pipeline setup land on the first few frames.
            for (int i = 0; i < 5; i++) { canvas.Invalidate(); canvas.Update(); }
            void Aim()
            {
                if (aim is null || glTerrain?.Wildlife?.Towards(aim, Core.Maths.Vec3.FromLatLon(options.CameraLatitude * Math.PI / 180, options.CameraLongitude * Math.PI / 180)) is not { } way) return;
                (options.HeadingDegrees, options.PitchDegrees) = (way.Heading > 180 ? way.Heading - 360 : way.Heading, way.Pitch);
            }
            Aim();
            glTerrain?.ResetTiming();

            const int frames = 30;
            double targetLat = options.CameraLatitude;
            if (probeWalk > 0) options.CameraLatitude = targetLat - probeWalk;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                if (probeWalk > 0)
                    options.CameraLatitude = targetLat - probeWalk + probeWalk * (i + 1) / frames;
                canvas.Invalidate(); canvas.Update();
            }
            double ms = clock.Elapsed.TotalMilliseconds / frames;
            Aim();

            report.AppendLine($"{regions:N0} regions at {canvas.Width}x{canvas.Height}: {ms:0.0} ms/frame ({1000 / ms:0} fps)");
            if (glTerrain is { } gt && !double.IsNaN(gt.GroundElevationField))
                report.AppendLine($"gpuElevation {gt.GroundElevationField:R} octaveCap {gt.GroundOctaveCap:R}");
            if (glTerrain != null) report.AppendLine("ground: " + glTerrain.GroundTiming);
            if (glTerrain != null) report.AppendLine("wildlife: " + glTerrain.WildlifeCensus);
            if (glTerrain?.Parity is { } parity) report.Append(parity);
            if (glTerrain?.GroundError is { } groundError) report.AppendLine("ground layer failed: " + groundError);
            // The moon's albedo map has failed to arrive in ways that only show up in a real
            // session, so every probe frame states whether it made it. Repeat runs of one vantage
            // are then a test for load races rather than a test of the picture.
            if (glTerrain is { } mt)
            {
                report.AppendLine($"moonTexture {mt.MoonTextureNote ?? "ok"}");
                report.AppendLine($"rockTextures {mt.RockTextureNote ?? "ok"}");
            }

            if (settleSeconds > 0)
                for (int i = 0; i < (int)(settleSeconds / probeDt); i++) { canvas.Invalidate(); canvas.Update(); }

            if (shotPath != null && canvas is GpuSkiaCanvas shotCanvas)
            {
                // On a busy machine Windows now and then lets a paint fall through, and with it the picture.
                File.Delete(shotPath);
                for (int go = 0; go < 5 && !File.Exists(shotPath); go++)
                {
                    shotCanvas.CaptureNextFrameTo = shotPath;
                    canvas.Invalidate();
                    canvas.Update();
                }
                report.AppendLine(File.Exists(shotPath) ? $"frame saved: {Path.GetFileName(shotPath)}" : $"frame NOT saved: {Path.GetFileName(shotPath)}");
            }

            host.Hide();
        }

        return report.ToString();
    }

    /// <summary>
    /// Prefers the GPU. The control has to exist and have a window handle before a GL context can
    /// be made current on it, so this forces handle creation and falls back to CPU raster if the
    /// context cannot be brought up.
    /// </summary>
    private static SkiaCanvasBase CreateCanvas()
    {
        var gpu = new GpuSkiaCanvas();
        try
        {
            _ = gpu.Handle; // realise the window so it has a device context
            if (gpu.TryInitialize()) return gpu;
        }
        catch (Exception)
        {
            // Any driver-level failure just means we use the raster path.
        }

        gpu.Dispose();
        return new SkiaCanvas();
    }

    // ------------------------------------------------------------------ controls

    private void BuildControls(Control host)
    {
        _panel = new ControlPanel(host);
        var p = _panel;

        void Regenerate() => RequestRegeneration();
        void Redraw() => InvalidateRender();

        p.Section("World");
        p.Buttons(
            ("Randomise", () => { _planetOptions.Seed = Random.Shared.Next(1, int.MaxValue); _panel.RefreshAll(); _arrivedAt = Standing; RequestRegeneration(); }),
            ("Regenerate", StartGeneration),
            ("Reset", () => { _planetOptions = new PlanetOptions(); _renderOptions = new RenderOptions(); _panel.RefreshAll(); RequestRegeneration(); }));
        p.IntSlider("Seed", 1, 1_000_000, () => _planetOptions.Seed, v => _planetOptions.Seed = v, Regenerate);
        p.IntSlider("Regions", 200, 120_000, () => _planetOptions.PointCount, v => _planetOptions.PointCount = v, Regenerate, logarithmic: true);
        p.Slider("Point jitter", 0, 1, () => _planetOptions.Jitter, v => _planetOptions.Jitter = v, Regenerate, "0.00");

        BuildPlaces(p);
        BuildWildlife(p);
        BuildTownLife(p);
        BuildWeather(p);

        p.Section("Tectonics");
        p.IntSlider("Plates", 2, 120, () => _planetOptions.PlateCount, v => _planetOptions.PlateCount = v, Regenerate);
        p.Slider("Oceanic plate share", 0, 1, () => _planetOptions.OceanicPlateFraction, v => _planetOptions.OceanicPlateFraction = v, Regenerate, "0.00");
        p.Slider("Drift speed", 0, 3, () => _planetOptions.PlateSpeed, v => _planetOptions.PlateSpeed = v, Regenerate, "0.00");
        p.Slider("Collision threshold", 0, 2, () => _planetOptions.CollisionThreshold, v => _planetOptions.CollisionThreshold = v, Regenerate, "0.00");

        p.Section("Elevation");
        p.Slider("Sea level", -0.6, 0.6, () => _planetOptions.SeaLevel, v => _planetOptions.SeaLevel = v, Regenerate, "0.000");
        p.Slider("Noise amount", 0, 0.8, () => _planetOptions.NoiseAmplitude, v => _planetOptions.NoiseAmplitude = v, Regenerate, "0.00");
        p.Slider("Noise frequency", 0.2, 12, () => _planetOptions.NoiseFrequency, v => _planetOptions.NoiseFrequency = v, Regenerate, "0.0");
        p.IntSlider("Noise octaves", 1, 9, () => _planetOptions.NoiseOctaves, v => _planetOptions.NoiseOctaves = v, Regenerate);
        p.Slider("Noise gain", 0.1, 0.9, () => _planetOptions.NoiseGain, v => _planetOptions.NoiseGain = v, Regenerate, "0.00");
        p.Slider("Contrast", 0.4, 3, () => _planetOptions.ElevationContrast, v => _planetOptions.ElevationContrast = v, Regenerate, "0.00");

        p.Section("Climate");
        p.Choice("Wind model", () => _planetOptions.WindModel, v => _planetOptions.WindModel = v, Regenerate);
        p.Slider("Wind bands", 1, 9, () => _planetOptions.WindBands, v => _planetOptions.WindBands = v, Regenerate, "0.0");
        p.Slider("Wind angle (uniform)", -180, 180, () => _planetOptions.WindAngleDegrees, v => _planetOptions.WindAngleDegrees = v, Regenerate, "0");
        p.Slider("Poleward tilt", -1, 1, () => _planetOptions.WindPolewardTilt, v => _planetOptions.WindPolewardTilt = v, Regenerate, "0.00");
        p.Slider("Evaporation", 0.05, 1, () => _planetOptions.Evaporation, v => _planetOptions.Evaporation = v, Regenerate, "0.00");
        p.Slider("Rainout per radian", 0, 5, () => _planetOptions.BaseRainRate, v => _planetOptions.BaseRainRate = v, Regenerate, "0.00");
        p.Slider("Orographic rain", 0, 12, () => _planetOptions.OrographicRain, v => _planetOptions.OrographicRain = v, Regenerate, "0.0");
        p.Slider("Moisture contrast", 0.3, 2.5, () => _planetOptions.MoistureGamma, v => _planetOptions.MoistureGamma = v, Regenerate, "0.00");

        p.Section("Temperature");
        p.Slider("Equator", 0, 1.5, () => _planetOptions.EquatorTemperature, v => _planetOptions.EquatorTemperature = v, Regenerate, "0.00");
        p.Slider("Poles", -1, 1, () => _planetOptions.PoleTemperature, v => _planetOptions.PoleTemperature = v, Regenerate, "0.00");
        p.Slider("Tropical width", 0.2, 4, () => _planetOptions.TemperatureLatitudeFalloff, v => _planetOptions.TemperatureLatitudeFalloff = v, Regenerate, "0.00");
        p.Slider("Altitude cooling", 0, 3, () => _planetOptions.TemperatureLapseRate, v => _planetOptions.TemperatureLapseRate = v, Regenerate, "0.00");
        p.Slider("Global offset", -0.5, 0.5, () => _planetOptions.TemperatureOffset, v => _planetOptions.TemperatureOffset = v, Regenerate, "0.00");

        p.Section("Rivers");
        p.Slider("Discharge factor", 0, 3, () => _planetOptions.RiverFlowFactor, v => _planetOptions.RiverFlowFactor = v, Regenerate, "0.00");
        p.Slider("Draw threshold", 0.02, 8, () => _renderOptions.RiverThreshold, v => _renderOptions.RiverThreshold = v, Redraw, "0.00");
        p.Slider("River width", 0.2, 8, () => _renderOptions.RiverWidth, v => _renderOptions.RiverWidth = v, Redraw, "0.0");

        p.Section("View");
        p.Choice("Projection", () => _renderOptions.Projection, v => _renderOptions.Projection = v, Redraw);
        p.Choice("Colour by", () => _renderOptions.ColorMode, v => _renderOptions.ColorMode = v, Redraw);
        p.Slider("Latitude", -90, 90, () => _renderOptions.CameraLatitude, v => _renderOptions.CameraLatitude = v, Redraw, "0.0");
        p.Slider("Longitude", -180, 180, () => _renderOptions.CameraLongitude, v => _renderOptions.CameraLongitude = v, Redraw, "0.0");
        p.Slider("Roll", -180, 180, () => _renderOptions.CameraRoll, v => _renderOptions.CameraRoll = v, Redraw, "0.0");
        p.Slider("Zoom", 0.2, CameraController.MaxZoom, () => _renderOptions.Zoom, v => _renderOptions.Zoom = v, Redraw, "0.##", logarithmic: true);

        p.Section("Surface view");
        p.Note("Projection 'Surface': stand on the planet.\nDrag looks around, wheel changes eye height.");
        p.Slider("Eye height (m)", 2, 50_000, () => _renderOptions.EyeHeightMeters, v => _renderOptions.EyeHeightMeters = v, Redraw, "0", logarithmic: true);
        p.Slider("Heading", -180, 180, () => _renderOptions.HeadingDegrees, v => _renderOptions.HeadingDegrees = v, Redraw, "0.0");
        p.Slider("Pitch", -85, RenderOptions.MaxPitchDegrees, () => _renderOptions.PitchDegrees, v => _renderOptions.PitchDegrees = v, Redraw, "0.0");
        p.Slider("Field of view", 30, 110, () => _renderOptions.SurfaceFovDegrees, v => _renderOptions.SurfaceFovDegrees = v, Redraw, "0");
        p.Slider("Look sensitivity", 0.5, 6, () => _renderOptions.LookSensitivity, v => _renderOptions.LookSensitivity = v, () => { }, "0.0");
        p.Slider("Terrain exaggeration", 0.5, 6, () => _renderOptions.SurfaceRelief, v => _renderOptions.SurfaceRelief = v, Redraw, "0.0");
        p.Slider("Mountains", 0, 3, () => _renderOptions.MountainRelief, v => _renderOptions.MountainRelief = v, Redraw, "0.00");
        p.Slider("Cliffs and tablelands", 0, 3, () => _renderOptions.CliffRelief, v => _renderOptions.CliffRelief = v, Redraw, "0.00");
        p.Slider("Gullies and valleys", 0, 2, () => _renderOptions.ErosionRelief, v => _renderOptions.ErosionRelief = v, Redraw, "0.00");
        p.Slider("Lowland relief", 0, 3, () => _renderOptions.LowlandRelief, v => _renderOptions.LowlandRelief = v, Redraw, "0.00");
        p.Slider("Rock feature size", 0.25, 4, () => _renderOptions.RockTextureSize, v => _renderOptions.RockTextureSize = v, Redraw, "0.00", logarithmic: true);
        p.Slider("Rock relief", 0, 2, () => _renderOptions.RockTextureRelief, v => _renderOptions.RockTextureRelief = v, Redraw, "0.00");
        p.Slider("Roll", -60, 60, () => _renderOptions.SurfaceRollDegrees, v => _renderOptions.SurfaceRollDegrees = v, Redraw, "0.0");
        p.Choice("Quality", () => _renderOptions.Quality, v => _renderOptions.Quality = v, Redraw);

        p.Section("Continuous terrain");
        p.Note("Per-pixel terrain with fractal detail that keeps\nrefining as you zoom towards the surface.");
        p.Check("Enabled (globe, biome mode)", () => _renderOptions.ContinuousTerrain, v => _renderOptions.ContinuousTerrain = v, Redraw);
        p.Slider("Detail height", 0, 0.6, () => _renderOptions.DetailAmplitude, v => _renderOptions.DetailAmplitude = v, Redraw, "0.000");
        p.Slider("Ridged", 0, 1, () => _renderOptions.DetailRidged, v => _renderOptions.DetailRidged = v, Redraw, "0.00");
        p.Slider("Detail onset", 0.5, 6, () => _renderOptions.DetailFrequencyScale, v => _renderOptions.DetailFrequencyScale = v, Redraw, "0.00");

        p.Section("Time");
        p.Note("Play runs the world: the sun sweeps at the\nmultiplier, water moves at nature's pace.\nPause freezes everything. Space toggles.");
        p.Buttons(
            ("Play / Pause", TogglePlay),
            ("-1 h", () => NudgeClock(-1)),
            ("+1 h", () => NudgeClock(1)),
            ("+1 day", () => NudgeClock(24)));
        p.Check("Playing", () => _renderOptions.ClockRunning, v => { _renderOptions.ClockRunning = v; _timeLastTick = DateTime.UtcNow; }, Redraw);
        p.Slider("Time of day (h)", 0, 24, () => _renderOptions.ClockHours, v => _renderOptions.ClockHours = v, Redraw, "0.00");
        p.Slider("Time of year (0 = northern spring)", 0, 1, () => _renderOptions.Season, v => _renderOptions.Season = v, Redraw, "0.00");
        p.Slider("Day speed (x real time)", 1, 21600, () => _renderOptions.ClockSpeed, v => _renderOptions.ClockSpeed = v, () => { }, "0", logarithmic: true);
        p.Check("Sun follows clock (off: azimuth/altitude sliders)", () => _renderOptions.SunFromClock, v => _renderOptions.SunFromClock = v, Redraw);

        p.Section("Moons");
        p.Note("Drawn in the surface view only, not on the globe.\n" +
               "Lit by the sun, so phases are geometry: 180° = full\n" +
               "moon, so it is up only at night and rides near the\n" +
               "zenith around midnight. 'Look at' aims the camera,\n" +
               "winding the clock if the moon is below the horizon.");
        p.Buttons(("Look at moon", LookAtMoon));
        p.IntSlider("Moons", 0, 4, () => _renderOptions.Moons.Count, ResizeMoons, Redraw);
        p.IntSlider("Edit moon", 1, 4, () => _moonSel + 1,
                    v => { _moonSel = Math.Clamp(v - 1, 0, 3); _panel.RefreshAll(); }, () => { });
        p.Slider("Radius (km)", 100, 10_000, () => SelectedMoon.RadiusKm, v => SelectedMoon.RadiusKm = v, Redraw, "0", logarithmic: true);
        p.Slider("Distance (1000 km)", 20, 2000, () => SelectedMoon.DistanceKm / 1000, v => SelectedMoon.DistanceKm = v * 1000, Redraw, "0", logarithmic: true);
        p.Slider("Reflectivity", 0.01, 1, () => SelectedMoon.Reflectivity, v => SelectedMoon.Reflectivity = v, Redraw, "0.00");
        p.Slider("Phase (° from sun)", 0, 360, () => SelectedMoon.PhaseDegrees, v => SelectedMoon.PhaseDegrees = v, Redraw, "0");
        p.Slider("Orbit tilt", -45, 45, () => SelectedMoon.OrbitTiltDegrees, v => SelectedMoon.OrbitTiltDegrees = v, Redraw, "0");
        p.Slider("Colour R", 0, 1, () => SelectedMoon.ColorR, v => SelectedMoon.ColorR = v, Redraw, "0.00");
        p.Slider("Colour G", 0, 1, () => SelectedMoon.ColorG, v => SelectedMoon.ColorG = v, Redraw, "0.00");
        p.Slider("Colour B", 0, 1, () => SelectedMoon.ColorB, v => SelectedMoon.ColorB = v, Redraw, "0.00");

        p.Section("Sea");
        p.Note("Waves, whitecaps and surf are generated from\nthe world seed and these conditions. The weather\noverrules them unless told not to, above.");
        p.Buttons(
            ("Calm", () => { _renderOptions.Sea = SeaState.Calm; _panel.RefreshAll(); InvalidateRender(); }),
            ("Moderate", () => { _renderOptions.Sea = SeaState.Moderate; _panel.RefreshAll(); InvalidateRender(); }),
            ("Storm", () => { _renderOptions.Sea = SeaState.Storm; _panel.RefreshAll(); InvalidateRender(); }));
        p.Slider("Wind speed (m/s)", 0, 30, () => _renderOptions.Sea.WindSpeed, v => _renderOptions.Sea.WindSpeed = v, Redraw, "0.0");
        p.Slider("Wind direction", -180, 180, () => _renderOptions.Sea.WindDirectionDegrees, v => _renderOptions.Sea.WindDirectionDegrees = v, Redraw, "0");
        p.Slider("Storm strength", 0, 1, () => _renderOptions.Sea.StormStrength, v => _renderOptions.Sea.StormStrength = v, Redraw, "0.00");
        p.Slider("Swell direction", -180, 180, () => _renderOptions.Sea.PrimarySwellDirectionDegrees, v => _renderOptions.Sea.PrimarySwellDirectionDegrees = v, Redraw, "0");
        p.Slider("Swell period (s)", 4, 20, () => _renderOptions.Sea.PrimarySwellPeriod, v => _renderOptions.Sea.PrimarySwellPeriod = v, Redraw, "0.0");
        p.Slider("Wave height x", 0, 2.5, () => _renderOptions.Sea.WaveHeightMultiplier, v => _renderOptions.Sea.WaveHeightMultiplier = v, Redraw, "0.00");
        p.Slider("Whitecaps", 0, 3, () => _renderOptions.Sea.WhitecapAmount, v => _renderOptions.Sea.WhitecapAmount = v, Redraw, "0.00");
        p.Slider("Foam persistence", 0.1, 3, () => _renderOptions.Sea.FoamPersistence, v => _renderOptions.Sea.FoamPersistence = v, Redraw, "0.00");
        p.Slider("Breakers", 0, 3, () => _renderOptions.Sea.BreakerStrength, v => _renderOptions.Sea.BreakerStrength = v, Redraw, "0.00");
        p.Slider("Shore wash", 0, 3, () => _renderOptions.Sea.ShoreWashStrength, v => _renderOptions.Sea.ShoreWashStrength = v, Redraw, "0.00");

        p.Section("Shoreline");
        p.Note("Depth zones the surf is built from.");
        p.Slider("Deep water (m)", 4, 40, () => _renderOptions.Ocean.DeepDepth, v => _renderOptions.Ocean.DeepDepth = v, Redraw, "0.0");
        p.Slider("Breaking depth (m)", 0.5, 8, () => _renderOptions.Ocean.BreakingDepth, v => _renderOptions.Ocean.BreakingDepth = v, Redraw, "0.0");
        p.Slider("Shoaling height x", 1, 3.5, () => _renderOptions.Ocean.ShoalingAmplitude, v => _renderOptions.Ocean.ShoalingAmplitude = v, Redraw, "0.00");
        p.Slider("Shoaling steepness x", 1, 4, () => _renderOptions.Ocean.ShoalingSteepness, v => _renderOptions.Ocean.ShoalingSteepness = v, Redraw, "0.00");
        p.Slider("Refraction to shore", 0, 1, () => _renderOptions.Ocean.RefractionStrength, v => _renderOptions.Ocean.RefractionStrength = v, Redraw, "0.00");
        p.Slider("Surf height x", 0.2, 2.5, () => _renderOptions.Ocean.SurfHeight, v => _renderOptions.Ocean.SurfHeight = v, Redraw, "0.00");
        p.Slider("Surf foam x", 0, 2, () => _renderOptions.Ocean.SurfFoam, v => _renderOptions.Ocean.SurfFoam = v, Redraw, "0.00");
        p.Slider("Wash run-up height (m)", 0.1, 2, () => _renderOptions.Ocean.MaxRunupHeight, v => _renderOptions.Ocean.MaxRunupHeight = v, Redraw, "0.00");
        p.Slider("Wet sand dries (s)", 2, 60, () => _renderOptions.Ocean.WetSandDryTime, v => _renderOptions.Ocean.WetSandDryTime = v, Redraw, "0");

        p.Section("Lighting");
        p.Slider("Hill shading", 0, 1.5, () => _renderOptions.HillshadeStrength, v => _renderOptions.HillshadeStrength = v, Redraw, "0.00");
        p.Note("Azimuth/altitude pin the sun to the camera;\nused only when the clock is off.");
        p.Slider("Sun azimuth", 0, 360, () => _renderOptions.SunAzimuth, v => _renderOptions.SunAzimuth = v, Redraw, "0");
        p.Slider("Sun altitude", 5, 90, () => _renderOptions.SunAltitude, v => _renderOptions.SunAltitude = v, Redraw, "0");
        p.Slider("Ambient", 0, 1, () => _renderOptions.Ambient, v => _renderOptions.Ambient = v, Redraw, "0.00");
        p.Slider("Globe lighting", 0, 1, () => _renderOptions.GlobeLighting, v => _renderOptions.GlobeLighting = v, Redraw, "0.00");
        p.Slider("Elevation tint", 0, 1, () => _renderOptions.ElevationTint, v => _renderOptions.ElevationTint = v, Redraw, "0.00");

        p.Section("Overlays");
        p.Check("Rivers", () => _renderOptions.ShowRivers, v => _renderOptions.ShowRivers = v, Redraw);
        p.Check("Realms (maps)", () => _renderOptions.ShowRealms, v => _renderOptions.ShowRealms = v, Redraw);
        p.Check("Towns and cities (maps)", () => _renderOptions.ShowSettlements, v => _renderOptions.ShowSettlements = v, Redraw);
        p.Check("Roads (maps)", () => _renderOptions.ShowRoads, v => _renderOptions.ShowRoads = v, Redraw);
        p.Check("What is traded, by road and by sea (maps)", () => _renderOptions.ShowTradeRoutes, v => _renderOptions.ShowTradeRoutes = v, Redraw);
        p.Check("Sea lanes (maps)", () => _renderOptions.ShowSeaLanes, v => _renderOptions.ShowSeaLanes = v, Redraw);
        p.Check("Coastline", () => _renderOptions.ShowCoastline, v => _renderOptions.ShowCoastline = v, Redraw);
        p.Check("Plate boundaries", () => _renderOptions.ShowPlateBoundaries, v => _renderOptions.ShowPlateBoundaries = v, Redraw);
        p.Check("Voronoi cell edges", () => _renderOptions.ShowCellEdges, v => _renderOptions.ShowCellEdges = v, Redraw);
        p.Check("Delaunay triangulation", () => _renderOptions.ShowDelaunay, v => _renderOptions.ShowDelaunay = v, Redraw);
        p.Check("Region points", () => _renderOptions.ShowRegionPoints, v => _renderOptions.ShowRegionPoints = v, Redraw);
        p.Check("Wind arrows", () => _renderOptions.ShowWind, v => _renderOptions.ShowWind = v, Redraw);
        p.Check("Graticule", () => _renderOptions.ShowGraticule, v => _renderOptions.ShowGraticule = v, Redraw);
        p.IntSlider("Graticule spacing", 5, 45, () => _renderOptions.GraticuleStep, v => _renderOptions.GraticuleStep = v, Redraw);
        p.Check("Starfield", () => _renderOptions.ShowStarfield, v => _renderOptions.ShowStarfield = v, Redraw);
        p.Check("Legend", () => _renderOptions.ShowLegend, v => _renderOptions.ShowLegend = v, Redraw);
        p.Check("Keep motion smooth at 4K (softens only when needed)", () => _adaptiveScaling, v => _adaptiveScaling = v, Redraw);
        p.Check("Trees and rocks", () => _renderOptions.ShowProps, v => _renderOptions.ShowProps = v, Redraw);
        p.Check("Caves", () => _renderOptions.ShowCaves, v => _renderOptions.ShowCaves = v, Redraw);
        p.Check("Debug: colour by LOD level", () => _renderOptions.ShowLodLevels, v => _renderOptions.ShowLodLevels = v, Redraw);
        p.Check("Debug: ocean (green=land, red=foam, blue=wet)", () => _renderOptions.ShowOceanDebug, v => _renderOptions.ShowOceanDebug = v, Redraw);

        p.Section("Export");
        p.IntSlider("PNG size", 400, 8000, () => _exportSize, v => _exportSize = v, () => { }, logarithmic: true);
        p.Buttons(("Save PNG", SavePng), ("Save preset", SavePreset), ("Load preset", LoadPreset));
        p.Note("Drag rotates; right-drag tilts; wheel zooms. Click\nsomebody to meet them. WASD moves (Shift sprints), E goes up\nand Q down, also into the sea. F5 randomises,\nCtrl+S saves a PNG.");
    }

    // ------------------------------------------------------------------ generation

    private void RequestRegeneration()
    {
        _debounce.Stop();
        _debounce.Start();
    }

    private void Rehearsed()
    {
        _rehearsed = true;
        if (_canvas is GpuSkiaCanvas canvas) canvas.Renew();
        InvalidateRender();
    }

    private void StartGeneration()
    {
        _debounce.Stop();
        int token = ++_generationToken;
        var options = _planetOptions.Clone();

        _generating = true;
        _status.Text = $"Generating {options.PointCount:N0} regions...";

        Task<Planet> planet = Task.Run(() => Planet.Generate(options));
        if (_canvas is GpuSkiaCanvas)
        {
            void Here(Action then) { if (!IsDisposed && IsHandleCreated) BeginInvoke(then); }
            var (rivers, weather, season) = (_renderOptions.RiverThreshold, _waveSeconds * _renderOptions.Weather.Pace, _renderOptions.Season);
            // Nobody will see the maps of a planet that has been replaced. Only the rehearsal takes any.
            bool first = _rehearsal is null;
            _sheets = planet.ContinueWith(made => first || token == Volatile.Read(ref _generationToken)
                ? new PlanetSheets(made.Result, rivers, weather, season)
                : throw new OperationCanceledException("There is a newer planet."), TaskScheduler.Default);
            _sheets.ContinueWith(_ => Here(InvalidateRender), TaskScheduler.Default);
            _rehearsal ??= new Rehearsal(_sheets, () => Here(Rehearsed));
        }
        planet.ContinueWith(task =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (token != _generationToken) return; // a newer request superseded this one
                _generating = false;

                if (task.IsFaulted)
                {
                    _status.Text = "Generation failed: " + task.Exception?.GetBaseException().Message;
                    return;
                }

                _planet = task.Result;
                UpdateStatus();
                InvalidateRender();
            });
        });
    }

    private double _lastFrameMs;

    /// <summary>Smooths the measured frame time so the status bar is readable while dragging.</summary>
    private void RecordFrameTime(double milliseconds)
    {
        _lastFrameMs = _lastFrameMs <= 0 ? milliseconds : _lastFrameMs * 0.8 + milliseconds * 0.2;
        // While time runs, its timer keeps the line up to date.
        if (!_camera.Dragging && !_renderOptions.ClockRunning) UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (_planet is null || _seekingCave) return;

        string frame = _lastFrameMs > 0
            ? $"   {_canvas.Backend}: {_lastFrameMs:0.0} ms/frame"
            : $"   {_canvas.Backend}";

        // Where the camera stands: latitude, longitude, and its altitude above sea level (the
        // terrain under it, read back from the height cache, plus the eye height). Elevation is in
        // rendered metres -- exaggeration included -- so it matches the world on screen.
        double lat = _renderOptions.CameraLatitude;
        double lon = _renderOptions.CameraLongitude;
        string pos = $"   {Math.Abs(lat):0.000}°{(lat >= 0 ? "N" : "S")} " +
                     $"{Math.Abs(lon):0.000}°{(lon >= 0 ? "E" : "W")}";
        if (_renderOptions.Projection == ProjectionKind.Surface && _glTerrain is not null)
        {
            double asl = _glTerrain.GroundMetersAboveSea + _renderOptions.EyeHeightMeters;
            pos += _glTerrain.Dived > 0
                ? $"   {_glTerrain.Dived:0.0} m under the sea (bottom at {_glTerrain.SeaDepth:N0} m)"
                : _glTerrain.Caves is { Inside: { } cave } caves
                ? $"   alt {caves.EyeLevel:N0} m ASL, in a cave ({cave.Length:0} m deep)"
                : $"   alt {asl:N0} m ASL (ground {_glTerrain.GroundMetersAboveSea:N0} m)";
        }

        // Where the sun and the first moon are in the local sky. Without this the moon is a thing
        // you hunt for: its phase IS its position relative to the sun, so a full moon is up only at
        // night and rides near the zenith at local midnight, and there is otherwise nothing on
        // screen to say whether it is behind you, below the horizon, or straight overhead.
        string sky = "";
        if (_renderOptions.Projection == ProjectionKind.Surface && _renderOptions.SunFromClock)
        {
            string Where(double azimuth, double altitude) => _renderOptions.AboveHorizon(altitude)
                ? $"{altitude:0}° up, {(azimuth + 360) % 360:000}°"
                : "below horizon";

            var (sunAz, sunAlt) = _renderOptions.SunAt(lat, lon);
            sky = $"   ☀ {Where(sunAz, sunAlt)}";
            if (_renderOptions.Moons.Count > 0)
            {
                var (moonAz, moonAlt) = _renderOptions.MoonAt(0, lat, lon);
                sky += $"   ☾ {Where(moonAz, moonAlt)}";
            }
        }

        // The transport state always shows: ▶ means the world is running (waves at least), and
        // the speed only matters when the sun is on the clock.
        var t = TimeSpan.FromHours(_renderOptions.ClockHours);
        string clock = $"   {(_renderOptions.ClockRunning ? "▶" : "⏸")} {t.Hours:00}:{t.Minutes:00}" +
                       (_renderOptions.ClockRunning ? $" ×{_renderOptions.ClockSpeed:0}" : "");
        if (_renderOptions.Projection == ProjectionKind.Surface) clock += $"   here {LocalTime()}{WeatherWords()}";

        if (_glTerrainError is not null) frame += $"   SIMPLE VIEW, terrain renderer failed: {_glTerrainError}";
        _status.Text =
            $"{_planet.RegionCount:N0} regions   {_planet.LandFraction:P1} land   " +
            $"generated in {_planet.GenerationTime.TotalMilliseconds:0} ms{frame}{pos}{sky}{clock}";
    }

    // ------------------------------------------------------------------ painting

    /// <summary>Marks the cached frames stale. Cheap; the work happens on the next paint.</summary>
    private void InvalidateRender()
    {
        _previewDirty = true;
        _fullDirty = true;
        // Orphan any in-flight full render. Without this its result would be adopted as current
        // even though it was drawn from the settings that just changed.
        _fullToken++;
        WantLand();
        _canvas.Invalidate();
    }

    private void OnPaintSurface(object? sender, SkiaPaintEventArgs e)
    {
        var canvas = e.Canvas;
        int width = e.Width, height = e.Height;

        if (_planet is null)
        {
            canvas.Clear(new SKColor(18, 20, 26));
            using var font = new SKFont(SKTypeface.Default, 14);
            using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(150, 158, 176) };
            canvas.DrawText(_generating ? "Generating..." : "No planet", 20, 32, font, paint);
            return;
        }

        if (_renderOptions.Projection == ProjectionKind.Surface && Preparing is { } wait)
        {
            canvas.Clear(new SKColor(18, 20, 26));
            using var font = new SKFont(SKTypeface.Default, 14);
            using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(150, 158, 176) };
            float line = 32;
            foreach (string words in wait.Split('\n')) { canvas.DrawText(words, 20, line, font, paint); line += 22; }
            return;
        }

        if (!PlanetRenderer.Ready(_planet, _renderOptions.RiverThreshold))
        {
            DrawMaps();
            // Until they are there the last picture stays, which is better to look at than none.
            if (_canvas.IsGpuAccelerated && _mapped is { } last && PlanetRenderer.Ready(last.Planet, last.Rivers))
            {
                RenderOptions options = InteractiveOptions().Clone();
                options.RiverThreshold = last.Rivers;
                options.ShowRealms = options.ShowSeaLanes = options.ShowRoads = options.ShowSettlements = options.ShowTradeRoutes = false;
                PlanetRenderer.Render(canvas, last.Planet, options, width, height);
            }
            else if (!_canvas.IsGpuAccelerated && (_full ?? _preview) is { } picture)
                canvas.DrawImage(picture, new SKRect(0, 0, width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
            else canvas.Clear(new SKColor(18, 20, 26));
            return;
        }
        _mapped = (_planet, _renderOptions.RiverThreshold);

        // On the GPU a full-resolution frame is cheap enough to redraw every paint, and its GL
        // context is bound to this thread so it could not be rendered in the background anyway.
        // That makes the preview/cache machinery below unnecessary.
        if (_canvas.IsGpuAccelerated)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            PlanetRenderer.Render(canvas, _planet, MapOptions(), width, height);
            RecordFrameTime(clock.Elapsed.TotalMilliseconds);
            return;
        }

        // A clean full-resolution frame is just a blit.
        if (!_fullDirty && _full is { } full && full.Width == width && full.Height == height)
        {
            canvas.DrawImage(full, 0, 0);
            return;
        }

        // Otherwise show the preview stretched to fill, and arrange for the sharp frame to follow.
        if (_previewDirty || _preview is null || !PreviewMatches(_preview, width, height))
            RenderPreview(width, height);

        if (_preview is { } preview)
        {
            canvas.DrawImage(preview, new SKRect(0, 0, width, height),
                             new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        }

        if (!_fullPending) _refine.Start();
    }

    /// <summary>The planet, and its least river, that the globe and the maps last showed.</summary>
    private (Planet Planet, double Rivers)? _mapped;
    private Task? _drawing;

    /// <summary>Works out the maps of this planet on another thread, and shows them.</summary>
    private void DrawMaps()
    {
        if (_drawing is { IsCompleted: false } || _planet is not { } planet) return;
        double rivers = _renderOptions.RiverThreshold;
        _drawing = Task.Run(() => new PlanetRenderer.Maps(planet, rivers)).ContinueWith(made =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (made.IsFaulted) { _status.Text = "Drawing the map failed: " + made.Exception?.GetBaseException().Message; return; }
                PlanetRenderer.Use(made.Result);
                _mapped = (planet, rivers);
                InvalidateRender();
            });
        });
    }

    private (int width, int height) PreviewSize(int width, int height)
    {
        int limit = PreviewMaxDimension;
        int longest = Math.Max(width, height);
        if (longest <= limit) return (width, height);
        double scale = (double)limit / longest;
        return (Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)));
    }

    private bool PreviewMatches(SKImage image, int width, int height)
    {
        var (w, h) = PreviewSize(width, height);
        return image.Width == w && image.Height == h;
    }

    /// <summary>Renders the low-resolution interactive frame. Fast enough to stay on the UI thread.</summary>
    private void RenderPreview(int width, int height)
    {
        if (_planet is null) return;

        var (w, h) = PreviewSize(width, height);
        _preview?.Dispose();
        _preview = RenderToImage(_planet, MapOptions(), w, h, fastPreview: true);
        _previewDirty = false;
    }

    private static SKImage RenderToImage(Planet planet, RenderOptions options, int width, int height,
                                         bool fastPreview = false)
    {
        using var bitmap = PlanetRenderer.RenderToBitmap(planet, options, width, height, fastPreview);
        return SKImage.FromBitmap(bitmap);
    }

    /// <summary>Kicks off the full-resolution frame on a worker thread.</summary>
    private void StartFullRender()
    {
        if (_planet is null || _camera.Dragging) return;

        int width = _canvas.Width, height = _canvas.Height;
        if (width <= 0 || height <= 0) return;

        var planet = _planet;
        var options = _renderOptions.Clone();
        int token = _fullToken;
        _fullPending = true;

        Task.Run(() => RenderToImage(planet, options, width, height))
            .ContinueWith(task =>
            {
                bool ok = task.Status == TaskStatus.RanToCompletion;
                if (IsDisposed || !IsHandleCreated)
                {
                    if (ok) task.Result.Dispose();
                    return;
                }

                BeginInvoke(() =>
                {
                    _fullPending = false;

                    if (IsDisposed || token != _fullToken)
                    {
                        // Superseded while rendering. Drop it and let the next paint reschedule --
                        // without the Invalidate the sharp frame would never arrive.
                        if (ok) task.Result.Dispose();
                        if (!IsDisposed) _canvas.Invalidate();
                        return;
                    }

                    if (!ok) return;

                    _full?.Dispose();
                    _full = task.Result;
                    _fullDirty = false;
                    _canvas.Invalidate();
                });
            });
    }

    /// <summary>
    /// Settings for the maps that this thread draws. As long as it is being worked out who lives where they
    /// go without the towns: waiting for that would freeze the window for all of it.
    /// </summary>
    private RenderOptions MapOptions()
    {
        RenderOptions options = InteractiveOptions();
        if (!(options.ShowRealms || options.ShowSeaLanes || options.ShowRoads || options.ShowSettlements || options.ShowTradeRoutes)) return options;
        SettledLand? land = Inhabitants.Known(_planet!, options);
        if (land != null && (!options.ShowTradeRoutes || TradeNetwork.Known(land) != null)) return options;

        options = options.Clone();
        options.ShowTradeRoutes = false;
        if (land == null) options.ShowRealms = options.ShowSeaLanes = options.ShowRoads = options.ShowSettlements = false;
        else if (_asking is not { IsCompleted: false })
            _asking = Task.Run(() => TradeNetwork.Of(land)).ContinueWith(_ => { if (!IsDisposed && IsHandleCreated) BeginInvoke(InvalidateRender); });
        return options;
    }

    private Task? _asking;

    /// <summary>Render settings for the interactive pass: overlays that cost per-edge work go.</summary>
    private RenderOptions InteractiveOptions()
    {
        if (!(_camera.Dragging || MovementActive)) return _renderOptions;

        var options = _renderOptions.Clone();
        options.ShowRivers = false;
        options.ShowCoastline = false;
        options.ShowCellEdges = false;
        options.ShowDelaunay = false;
        options.ShowGraticule = false;
        options.ShowRegionPoints = false;
        options.ShowWind = false;
        return options;
    }

    // ------------------------------------------------------------------ interaction

    // FPS-style look: while the left button is held in the surface view, the pointer is hidden
    // and recentred every move, so turning is unbounded and driven by raw deltas.
    private bool _fpsLook;
    private Point _lookRestore;

    private Point LookCenterScreen()
        => _canvas.PointToScreen(new Point(_canvas.Width / 2, _canvas.Height / 2));

    private void OnCanvasMouseDown(object? sender, MouseEventArgs e)
    {
        _camera.Down(e.Button, e.Location, _renderOptions);

        if (e.Button == MouseButtons.Left && _renderOptions.Projection == ProjectionKind.Surface)
        {
            _fpsLook = true;
            _dragged = 0;
            _lookRestore = Cursor.Position;
            Cursor.Hide();
            _canvas.Capture = true;
            Cursor.Position = LookCenterScreen();
        }
    }

    private void OnCanvasMouseMove(object? sender, MouseEventArgs e)
    {
        if (_fpsLook)
        {
            Point center = LookCenterScreen();
            Point now = Cursor.Position;
            int dx = now.X - center.X, dy = now.Y - center.Y;
            if (dx == 0 && dy == 0) return; // the recentring itself
            Cursor.Position = center;
            _dragged += Math.Abs(dx) + Math.Abs(dy);

            if (!_camera.Look(dx, dy, _canvas.Size, _renderOptions)) return;

            _panel.RefreshAll();
            UpdateStatus();
            _refine.Stop();
            _previewDirty = true;
            _fullDirty = true;
            _canvas.Invalidate();
            return;
        }

        if (!_camera.Move(e.Location, _canvas.Size, _renderOptions)) return;

        _panel.RefreshAll();
        UpdateStatus();

        // Only the preview is worth producing mid-drag; the sharp frame waits for the drag to end.
        _refine.Stop();
        _previewDirty = true;
        _fullDirty = true;
        _canvas.Invalidate();
    }

    private void OnCanvasMouseUp(object? sender, MouseEventArgs e)
    {
        if (_fpsLook && e.Button == MouseButtons.Left)
        {
            _fpsLook = false;
            _canvas.Capture = false;
            Cursor.Position = _lookRestore;
            Cursor.Show();
            if (_dragged < 5) OnClicked(_canvas.PointToClient(_lookRestore));
        }

        bool wasDragging = _camera.Dragging;
        _camera.Up(e.Button);
        if (wasDragging && !_camera.Dragging) InvalidateRender();
    }

    private void OnCanvasMouseWheel(object? sender, MouseEventArgs e)
    {
        _camera.DeepestDive = _glTerrain?.DeepestDive ?? 0;
        if (!_camera.Wheel(e.Delta, _renderOptions)) return;
        _panel.RefreshAll();
        InvalidateRender();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // WASD moves the camera (see CameraController.Nudge); the old R/S hotkeys moved to
        // F5/Ctrl+S so movement keys stay clean.
        if (e.KeyCode is Keys.W or Keys.A or Keys.S or Keys.D or Keys.Q or Keys.E && !e.Control)
        {
            if (_moveKeys.Add(e.KeyCode) && _moveKeys.Count == 1) _moveTimer.Start();
            e.Handled = true;
            return;
        }

        switch (e.KeyCode)
        {
            case Keys.Space:
                TogglePlay();
                e.Handled = true;
                break;
            case Keys.F5:
                _planetOptions.Seed = Random.Shared.Next(1, int.MaxValue);
                _panel.RefreshAll();
                _arrivedAt = Standing;
                StartGeneration();
                break;
            case Keys.S when e.Control:
                SavePng();
                break;
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is Keys.W or Keys.A or Keys.S or Keys.D or Keys.Q or Keys.E)
        {
            _moveKeys.Remove(e.KeyCode);
            if (_moveKeys.Count == 0)
            {
                _moveTimer.Stop();
                InvalidateRender(); // sharp frame after movement stops
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _fullToken++; // orphan any in-flight render so its result is discarded
            _preview?.Dispose();
            _full?.Dispose();
            _glTerrain?.Dispose();
        }
        base.Dispose(disposing);
    }

    // ------------------------------------------------------------------ files

    private void SavePng()
    {
        if (_planet is null) return;

        using var dialog = new SaveFileDialog
        {
            Filter = "PNG image|*.png",
            FileName = $"planet-{_planetOptions.Seed}.png"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        int width = _exportSize;
        int height = _renderOptions.Projection == ProjectionKind.Globe ? _exportSize : _exportSize / 2;

        try
        {
            Cursor = Cursors.WaitCursor;
            PlanetRenderer.SavePng(_planet, _renderOptions, width, height, dialog.FileName);
            _status.Text = $"Saved {dialog.FileName} ({width}x{height})";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void SavePreset()
    {
        using var dialog = new SaveFileDialog { Filter = "Planet preset|*.json", FileName = "planet.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            Preset.Save(dialog.FileName, _planetOptions, _renderOptions);
            _status.Text = $"Saved preset {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save preset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void LoadPreset()
    {
        using var dialog = new OpenFileDialog { Filter = "Planet preset|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var preset = Preset.Load(dialog.FileName);
            _planetOptions = preset.Planet;
            _renderOptions = preset.Render;
            _panel.RefreshAll();
            StartGeneration();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not load preset", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
