using PlanetGen.Core.Maths;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>
/// Translates mouse and key input into camera changes on a <see cref="RenderOptions"/>. Kept out
/// of the form so the mapping is testable and has one home as gestures accumulate.
///
/// Globe: left-drag grabs the planet -- the point under the cursor follows the cursor regardless
/// of view roll or latitude. Right-drag is the tilt/zoom gesture: pull up to dive toward the
/// surface (zooming in until the view can pitch off nadir, then seamlessly handing over to the
/// perspective surface renderer, which is what can draw a horizon); pull down to zoom back out.
/// Right-drag locks to its dominant axis a few pixels in, so tilting never smears into rolling.
///
/// Surface: left-drag looks around (heading + pitch through the current roll, so the view follows
/// the mouse in screen space). Right-drag vertical tilts; past straight-down it hands back to the
/// globe and keeps zooming out in the same motion. Right-drag horizontal (axis-locked) rolls.
/// WASD walks/strafes at a speed proportional to eye height; Shift sprints; E rises and Q sinks. Where there
/// is sea under the camera, going down does not end at the surface: then W swims the way one looks.
/// </summary>
public sealed class CameraController
{
    private enum Axis { Undecided, Horizontal, Vertical }

    private MouseButtons _button = MouseButtons.None;
    private Point _origin;
    private Axis _axis;

    // Camera state captured at mouse-down (or gesture re-anchor); drags are absolute against it.
    private Vec3 _center, _right, _up;
    private double _zoom, _globeRoll;
    private double _heading, _pitch, _roll;

    public const double MaxZoom = 2_000_000;

    /// <summary>Globe zoom at which the tilt gesture hands over to the surface view (~55 km eye).</summary>
    private const double TiltZoomThreshold = 200;

    /// <summary>
    /// Globe visible width is diameter/zoom; the surface camera at nadir sees ~1.15x its eye
    /// height with a 60-degree fov. Equating the two keeps the tilt transition scale-continuous.
    /// </summary>
    private const double EyeMetersPerInverseZoom = 11_080_000;

    /// <summary>Eye height whose surface view matches the globe at the crossover zoom (~55 km).</summary>
    private const double SeamEyeMeters = EyeMetersPerInverseZoom / TiltZoomThreshold;

    /// <summary>
    /// Hands the camera from the globe to the surface renderer. There is no mode to enable: the two
    /// renderers are two halves of one continuous descent, and this is the join. Both sides already
    /// share the centre point, so continuity is a matter of carrying the scale across (via
    /// <see cref="EyeMetersPerInverseZoom"/>) and carrying the orientation across -- the globe looks
    /// straight down, so the surface view must start at true nadir, and the globe's roll is the
    /// surface's heading.
    /// </summary>
    private static void EnterSurface(RenderOptions options, double eyeMeters, double pitchDegrees)
    {
        options.Projection = ProjectionKind.Surface;
        options.EyeHeightMeters = Math.Clamp(eyeMeters, MinEyeMeters, SeamEyeMeters);
        options.HeadingDegrees = Wrap180(-options.CameraRoll);
        options.PitchDegrees = Math.Clamp(pitchDegrees, -90, RenderOptions.MaxPitchDegrees);
        options.SurfaceRollDegrees = 0;
        options.CameraRoll = 0;
        options.Zoom = EyeMetersPerInverseZoom / Math.Max(MinEyeMeters, options.EyeHeightMeters);
    }

    /// <summary>
    /// The exact inverse of <see cref="EnterSurface"/>: same scale, and the heading becomes the
    /// globe's roll again so a descent and the climb back out land on the same orientation.
    /// </summary>
    private static void EnterGlobe(RenderOptions options, double eyeMeters)
    {
        options.Projection = ProjectionKind.Globe;
        options.Zoom = Math.Clamp(EyeMetersPerInverseZoom / Math.Max(MinEyeMeters, eyeMeters), 0.2, TiltZoomThreshold);
        options.CameraRoll = Wrap180(-options.HeadingDegrees);
        options.SurfaceRollDegrees = 0;
        options.DiveMeters = 0;
    }

    private const double MinEyeMeters = 2;

    /// <summary>Far enough out that the whole planet fits in frame.</summary>
    private const double MaxEyeMeters = 30_000_000;

    public void Down(MouseButtons button, Point position, RenderOptions options)
    {
        if (button is not (MouseButtons.Left or MouseButtons.Right)) return;
        _button = button;
        _axis = Axis.Undecided;
        Anchor(position, options);
    }

    /// <summary>Re-baselines the gesture mid-drag (used when it crosses the globe/surface seam).</summary>
    private void Anchor(Point position, RenderOptions options)
    {
        _origin = position;
        _heading = options.HeadingDegrees;
        _pitch = options.PitchDegrees;
        _roll = options.SurfaceRollDegrees;
        _zoom = options.Zoom;
        _globeRoll = options.CameraRoll;
        (_center, _right, _up) = GlobeBasis(options);
    }

    public void Up(MouseButtons button)
    {
        if (button == _button) _button = MouseButtons.None;
    }

    public bool Dragging => _button != MouseButtons.None;

    /// <summary>Applies a drag update. Returns true when anything changed.</summary>
    public bool Move(Point position, Size canvas, RenderOptions options)
    {
        if (_button == MouseButtons.None) return false;

        double dx = position.X - _origin.X;
        double dy = position.Y - _origin.Y;

        // Right-drag locks to its dominant axis so tilting never bleeds into rolling.
        if (_button == MouseButtons.Right && _axis == Axis.Undecided && Math.Abs(dx) + Math.Abs(dy) > 8)
            _axis = Math.Abs(dx) > Math.Abs(dy) ? Axis.Horizontal : Axis.Vertical;

        if (options.Projection == ProjectionKind.Surface)
            MoveSurface(dx, dy, position, canvas, options);
        else
            MoveGlobe(dx, dy, position, canvas, options);

        return true;
    }

    private void MoveSurface(double dx, double dy, Point position, Size canvas, RenderOptions options)
    {
        double perPixel = options.SurfaceFovDegrees / Math.Max(1, canvas.Height);

        if (_button == MouseButtons.Left)
        {
            // Map the screen-space drag through the roll so the view follows the mouse even with
            // a tilted horizon. Screen-right is (unrolled right)*cos r + (unrolled up)*sin r, so a
            // horizontal drag contributes +sin r to pitch; screen-down contributes -cos r.
            double rollRad = _roll * Math.PI / 180.0;
            double cr = Math.Cos(rollRad), sr = Math.Sin(rollRad);
            options.HeadingDegrees = Wrap180(_heading + (dx * cr + dy * sr) * perPixel);
            options.PitchDegrees = Math.Clamp(_pitch + (dx * sr - dy * cr) * perPixel, -90, RenderOptions.MaxPitchDegrees);
            return;
        }

        if (_axis == Axis.Horizontal)
        {
            options.SurfaceRollDegrees = Math.Clamp(_roll + dx * perPixel * 1.5, -60, 60);
            return;
        }

        // Vertical (or undecided): tilt. Past straight-down the same motion becomes globe zoom-out.
        double pitch = _pitch - dy * perPixel;
        if (pitch < -90)
        {
            EnterGlobe(options, options.EyeHeightMeters);
            Anchor(position, options);     // the gesture continues on the globe side
            _axis = Axis.Vertical;
            return;
        }

        options.PitchDegrees = Math.Clamp(pitch, -90, RenderOptions.MaxPitchDegrees);
    }

    private void MoveGlobe(double dx, double dy, Point position, Size canvas, RenderOptions options)
    {
        if (_button == MouseButtons.Left)
        {
            // Grab the planet: rotate the whole camera basis rigidly about its own screen axes by
            // the angle the drag subtends at the globe centre, then read lat/lon/roll back off the
            // rotated basis. Dragging right always moves the terrain right, whatever the roll or
            // latitude, and dragging across a pole just works.
            double radiusPx = Math.Min(canvas.Width, canvas.Height) * 0.47 * Math.Max(0.05, _zoom);
            double ax = -dx / radiusPx;
            double ay = -dy / radiusPx;

            Vec3 center = _center.RotatedAround(_up, ax);
            Vec3 right = _right.RotatedAround(_up, ax);
            Vec3 up = _up;

            center = center.RotatedAround(right, ay).Normalized();
            up = up.RotatedAround(right, ay).Normalized();

            options.CameraLatitude = center.Latitude * 180.0 / Math.PI;
            options.CameraLongitude = center.Longitude * 180.0 / Math.PI;

            // Roll is whatever angle the rotated screen-up now makes with local north. Note the
            // sign: the projection builds up = north rotated by +roll about the view axis, which
            // lands it at (-sin r) along east -- so east's coefficient is negated to recover r.
            Vec3.TangentFrame(center, out Vec3 east, out Vec3 north);
            options.CameraRoll = Math.Atan2(-up.Dot(east), up.Dot(north)) * 180.0 / Math.PI;
            return;
        }

        if (_axis == Axis.Horizontal)
        {
            options.CameraRoll = Wrap180(_globeRoll + dx * 0.3);
            return;
        }

        // Vertical tilt/zoom continuum: pulling up zooms in; past the threshold the view pitches
        // off nadir into the surface renderer, all in one motion. Pulling down zooms out.
        double zoom = Math.Clamp(_zoom * Math.Exp(-dy * 0.008), 0.2, MaxZoom);
        if (dy < 0 && zoom >= TiltZoomThreshold)
        {
            EnterSurface(options, SeamEyeMeters, -90);
            Anchor(position, options);     // the gesture continues tilting on the surface side
            _axis = Axis.Vertical;
            return;
        }

        options.Zoom = zoom;
    }

    /// <summary>
    /// WASD movement: <paramref name="rightUnits"/>/<paramref name="forwardUnits"/> in -1..1,
    /// applied for <paramref name="dtSeconds"/>. Speed scales with eye height (surface) or with
    /// the visible extent (globe), so travel always feels the same on screen.
    /// </summary>
    public bool Nudge(double rightUnits, double forwardUnits, double dtSeconds, bool sprint, RenderOptions options)
    {
        if (rightUnits == 0 && forwardUnits == 0) return false;

        double headingRad;
        double metersPerSecond;

        if (options.Projection == ProjectionKind.Surface && options.DiveMeters > 0 && DeepestDive > 0)
        {
            double pitch = options.PitchDegrees * Math.PI / 180;
            headingRad = options.HeadingDegrees * Math.PI / 180.0;
            metersPerSecond = SwimSpeed(sprint, options);
            // Up is a way to go like any other, but the surface only gives way to somebody who means it.
            Sink(-forwardUnits * Math.Sin(pitch) * metersPerSecond * dtSeconds, options, surface: false);
            forwardUnits *= Math.Cos(pitch);
        }
        else if (options.Projection == ProjectionKind.Surface)
        {
            options.DiveMeters = 0;
            headingRad = options.HeadingDegrees * Math.PI / 180.0;
            metersPerSecond = Math.Max(3, options.EyeHeightMeters) * 1.2 * (sprint ? 5 : 1);
        }
        else if (options.Projection == ProjectionKind.Globe)
        {
            // Screen-up on the globe is north rotated by -roll.
            headingRad = -options.CameraRoll * Math.PI / 180.0;
            metersPerSecond = 6_371_000.0 * 1.5 / Math.Max(0.2, options.Zoom) * (sprint ? 4 : 1);
        }
        else return false;

        double meters = metersPerSecond * dtSeconds;
        double angle = meters / 6_371_000.0;

        double dNorth = forwardUnits * Math.Cos(headingRad) - rightUnits * Math.Sin(headingRad);
        double dEast = forwardUnits * Math.Sin(headingRad) + rightUnits * Math.Cos(headingRad);

        double latRad = options.CameraLatitude * Math.PI / 180.0;
        options.CameraLatitude = Math.Clamp(
            options.CameraLatitude + dNorth * angle * 180.0 / Math.PI, -89.9, 89.9);
        options.CameraLongitude = Wrap180(
            options.CameraLongitude + dEast * angle / Math.Max(0.05, Math.Cos(latRad)) * 180.0 / Math.PI);
        return true;
    }

    /// <summary>The deepest one can go where the camera is, metres, or 0 where there is no sea.</summary>
    public double DeepestDive { get; set; }

    /// <summary>Less than this and the head is out of the water, metres.</summary>
    private const double Shallowest = 0.75;

    /// <summary>At a diver's pace near the bottom or the surface, and faster with nothing around but water.</summary>
    private double SwimSpeed(bool sprint, RenderOptions options)
        => (2.4 + 0.05 * Math.Min(options.DiveMeters, Math.Max(0, DeepestDive - options.DiveMeters))) * (sprint ? 4 : 1);

    private void Sink(double meters, RenderOptions options, bool surface)
    {
        double to = Math.Min(options.DiveMeters + meters, DeepestDive);
        options.DiveMeters = to >= Shallowest ? to : surface ? 0 : Shallowest;
    }

    /// <summary>Straight up or down, <paramref name="units"/> from -1 to 1: through the air by a share of the height, in the sea by the metre.</summary>
    public bool Rise(double units, double dtSeconds, bool sprint, RenderOptions options)
    {
        if (units == 0 || options.Projection != ProjectionKind.Surface) return false;
        if (options.DiveMeters > 0 && DeepestDive > 0) Sink(-units * SwimSpeed(sprint, options) * dtSeconds, options, surface: true);
        else if (units < 0 && options.EyeHeightMeters <= MinEyeMeters * 1.02 && DeepestDive > 0) options.DiveMeters = Math.Min(DeepestDive, Shallowest * 1.4);
        else options.EyeHeightMeters = Math.Clamp(options.EyeHeightMeters * Math.Exp(units * (sprint ? 3 : 1) * dtSeconds), MinEyeMeters, MaxEyeMeters);
        return true;
    }

    /// <summary>
    /// FPS-style incremental look for the surface view: applies a raw mouse delta (pointer is
    /// captured and recentred by the caller, so deltas are unbounded), roll-aware, scaled by
    /// <see cref="RenderOptions.LookSensitivity"/>.
    /// </summary>
    public bool Look(double dxPixels, double dyPixels, Size canvas, RenderOptions options)
    {
        if (dxPixels == 0 && dyPixels == 0) return false;

        double perPixel = options.SurfaceFovDegrees / Math.Max(1, canvas.Height)
                        * Math.Clamp(options.LookSensitivity, 0.1, 10);
        double rollRad = options.SurfaceRollDegrees * Math.PI / 180.0;
        double cr = Math.Cos(rollRad), sr = Math.Sin(rollRad);

        options.HeadingDegrees = Wrap180(options.HeadingDegrees + (dxPixels * cr + dyPixels * sr) * perPixel);
        options.PitchDegrees = Math.Clamp(options.PitchDegrees + (dxPixels * sr - dyPixels * cr) * perPixel, -90, RenderOptions.MaxPitchDegrees);
        return true;
    }

    /// <summary>Applies a wheel update. Returns true when anything changed.</summary>
    public bool Wheel(int delta, RenderOptions options)
    {
        // The wheel is the whole descent, orbit to ground, and it crosses the renderer seam on its
        // own. Nothing to trigger and nothing to enable: zoom in far enough and you are standing on
        // the planet looking down, zoom back out and you are in orbit again.
        if (options.Projection == ProjectionKind.Surface)
        {
            // At the surface of the sea it goes on down, and up again the same way.
            if (DeepestDive > 0 && (options.DiveMeters > 0 || delta > 0 && options.EyeHeightMeters <= MinEyeMeters * 1.02))
            {
                Sink(options.DiveMeters <= 0 ? Shallowest * 1.6 : (0.5 + 0.10 * options.DiveMeters) * delta / 120.0, options, surface: true);
                return true;
            }

            // One uninterrupted range. There is no longer a second renderer to hand over to, so
            // the wheel runs from standing on the ground to seeing the whole planet.
            options.EyeHeightMeters = Math.Clamp(
                options.EyeHeightMeters * Math.Pow(1.0015, -delta), MinEyeMeters, MaxEyeMeters);
            return true;
        }

        if (options.Projection == ProjectionKind.Globe)
        {
            double zoom = options.Zoom * Math.Pow(1.0015, delta);
            // Enter at the eye height this zoom already implies rather than snapping to the seam,
            // so a single wheel notch keeps its scale across the join instead of jumping.
            if (zoom > TiltZoomThreshold) EnterSurface(options, EyeMetersPerInverseZoom / zoom, -90);
            else options.Zoom = Math.Clamp(zoom, 0.2, TiltZoomThreshold);
            return true;
        }

        return false;
    }

    /// <summary>The globe camera basis for the current options: centre, screen-right, screen-up.
    /// Must match <see cref="OrthographicProjection"/>'s constructor exactly.</summary>
    private static (Vec3 center, Vec3 right, Vec3 up) GlobeBasis(RenderOptions options)
    {
        double lat = options.CameraLatitude * Math.PI / 180.0;
        double lon = options.CameraLongitude * Math.PI / 180.0;
        double roll = options.CameraRoll * Math.PI / 180.0;

        Vec3 center = Vec3.FromLatLon(lat, lon);
        Vec3.TangentFrame(center, out Vec3 east, out Vec3 north);
        Vec3 right = east.RotatedAround(center, roll).Normalized();
        Vec3 up = north.RotatedAround(center, roll).Normalized();
        return (center, right, up);
    }

    private static double Wrap180(double degrees)
    {
        degrees = (degrees + 180) % 360;
        if (degrees < 0) degrees += 360;
        return degrees - 180;
    }
}
