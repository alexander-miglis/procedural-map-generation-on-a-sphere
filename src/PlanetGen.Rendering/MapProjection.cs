using PlanetGen.Core.Geometry;
using PlanetGen.Core.Internal;
using PlanetGen.Core.Maths;
using SkiaSharp;

namespace PlanetGen.Rendering;

/// <summary>
/// Maps unit-sphere points to canvas pixels. Implementations must cope with polygons that cross
/// the antimeridian or wrap a pole, otherwise Voronoi cells there smear across the whole map.
///
/// Triangle centres are the corners of every Voronoi cell, and each one is shared by three cells
/// and by any overlay drawn along cell edges. Rather than projecting them once per use,
/// <see cref="Prepare"/> projects each exactly once per frame into flat arrays and the drawing
/// methods then take triangle indices. For Mollweide in particular this replaces an eight-step
/// Newton solve per vertex per use with a single array read.
/// </summary>
public abstract class MapProjection
{
    protected const double TwoPi = Math.PI * 2;
    protected const int MaxRingVertices = 64;

    public int Width { get; }
    public int Height { get; }

    protected MapProjection(int width, int height)
    {
        Width = width;
        Height = height;
    }

    /// <summary>
    /// Projects every triangle centre of <paramref name="mesh"/> into internal caches. Must be
    /// called before <see cref="AppendRing"/> or <see cref="AppendTriangleEdge"/>.
    /// </summary>
    public abstract void Prepare(SphereMesh mesh);

    /// <summary>The region of the canvas the map occupies. Everything is clipped to this.</summary>
    public abstract SKPath CreateOutline();

    /// <summary>Projects a single point. Returns false if it is not visible.</summary>
    public abstract bool ProjectPoint(Vec3 p, out SKPoint pt);

    /// <summary>
    /// Appends a closed ring of triangle centres to <paramref name="path"/> as one or more
    /// contours. Returns false if the ring is not visible at all.
    /// </summary>
    public abstract bool AppendRing(ReadOnlySpan<int> triangles, SKPath path);

    /// <summary>Appends the Voronoi edge joining two triangle centres, split at the seam if needed.</summary>
    public abstract void AppendTriangleEdge(int t0, int t1, SKPath path);

    /// <summary>Appends an arbitrary segment. Used by the graticule, wind and wireframe overlays.</summary>
    public abstract void AppendSegment(Vec3 a, Vec3 b, SKPath path);

    /// <summary>True when the projection hides half the planet, so overlays can skip hidden work.</summary>
    public virtual bool HidesFarSide => false;

    /// <summary>
    /// Wraps into -pi..pi. Inputs are differences of values already in that range, so a pair of
    /// comparisons is exact and much cheaper than a remainder.
    /// </summary>
    protected static double WrapLongitude(double lon)
    {
        if (lon > Math.PI) { lon -= TwoPi; if (lon > Math.PI) lon -= TwoPi * Math.Floor((lon + Math.PI) / TwoPi); }
        else if (lon < -Math.PI) { lon += TwoPi; if (lon < -Math.PI) lon -= TwoPi * Math.Floor((lon + Math.PI) / TwoPi); }
        return lon;
    }

    public static MapProjection Create(ProjectionKind kind, int width, int height, RenderOptions options)
        => kind switch
        {
            ProjectionKind.Globe => new OrthographicProjection(width, height, options),
            ProjectionKind.Equirectangular => new EquirectangularProjection(width, height, options),
            ProjectionKind.Mollweide => new MollweideProjection(width, height, options),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
}

/// <summary>Orthographic globe. The far hemisphere is culled; cells straddling the limb are
/// clamped onto it so they do not fold back over the visible face.</summary>
public sealed class OrthographicProjection : MapProjection
{
    private readonly Vec3 _right, _up, _toViewer;
    private readonly float _radius, _cx, _cy;

    private float[] _tx = Array.Empty<float>();
    private float[] _ty = Array.Empty<float>();
    private bool[] _visible = Array.Empty<bool>();

    /// <summary>Screen-right direction in world space.</summary>
    public Vec3 Right => _right;
    /// <summary>Screen-up direction in world space.</summary>
    public Vec3 Up => _up;
    /// <summary>Direction from the planet centre towards the camera.</summary>
    public Vec3 ToViewer => _toViewer;
    public float Radius => _radius;
    public SKPoint Center => new(_cx, _cy);

    public OrthographicProjection(int width, int height, RenderOptions options)
        : base(width, height)
    {
        double lat = options.CameraLatitude * Math.PI / 180.0;
        double lon = options.CameraLongitude * Math.PI / 180.0;
        double roll = options.CameraRoll * Math.PI / 180.0;

        Vec3 center = Vec3.FromLatLon(lat, lon);
        Vec3.TangentFrame(center, out Vec3 east, out Vec3 north);

        _toViewer = center;
        _right = east.RotatedAround(center, roll).Normalized();
        _up = north.RotatedAround(center, roll).Normalized();

        _radius = (float)(Math.Min(width, height) * 0.47 * Math.Max(0.05, options.Zoom));
        _cx = width / 2f;
        _cy = height / 2f;
    }

    public override bool HidesFarSide => true;

    public override void Prepare(SphereMesh mesh)
    {
        int count = mesh.TriangleCount;
        if (_tx.Length < count)
        {
            _tx = new float[count];
            _ty = new float[count];
            _visible = new bool[count];
        }

        Vec3 right = _right, up = _up, toViewer = _toViewer;
        float radius = _radius, cx = _cx, cy = _cy;
        var xs = _tx; var ys = _ty; var vis = _visible;
        var centres = mesh.TriangleXyz;

        Work.ForRanges(count, (from, to) =>
        {
            for (int t = from; t < to; t++)
            {
                Vec3 p = centres[t];
                double u = p.Dot(right), v = p.Dot(up), w = p.Dot(toViewer);
                bool front = w > 0;
                vis[t] = front;

                if (!front)
                {
                    // Push far-side vertices out onto the silhouette so cells straddling the limb
                    // do not fold back across the visible face.
                    double len = Math.Sqrt(u * u + v * v);
                    if (len > 1e-12) { u /= len; v /= len; }
                    else { u = 1; v = 0; }
                }

                xs[t] = cx + (float)(u * radius);
                ys[t] = cy - (float)(v * radius);
            }
        });
    }

    public override SKPath CreateOutline()
    {
        var path = new SKPath();
        path.AddCircle(_cx, _cy, _radius);
        return path;
    }

    public override bool ProjectPoint(Vec3 p, out SKPoint pt)
    {
        double u = p.Dot(_right), v = p.Dot(_up), w = p.Dot(_toViewer);
        pt = new SKPoint(_cx + (float)(u * _radius), _cy - (float)(v * _radius));
        return w > 0;
    }

    public override bool AppendRing(ReadOnlySpan<int> triangles, SKPath path)
    {
        if (triangles.Length < 3) return false;

        bool anyVisible = false;
        for (int i = 0; i < triangles.Length; i++)
        {
            if (_visible[triangles[i]]) { anyVisible = true; break; }
        }
        if (!anyVisible) return false;

        int t0 = triangles[0];
        path.MoveTo(_tx[t0], _ty[t0]);
        for (int i = 1; i < triangles.Length; i++)
        {
            int t = triangles[i];
            path.LineTo(_tx[t], _ty[t]);
        }
        path.Close();
        return true;
    }

    public override void AppendTriangleEdge(int t0, int t1, SKPath path)
    {
        if (!_visible[t0] || !_visible[t1]) return;
        path.MoveTo(_tx[t0], _ty[t0]);
        path.LineTo(_tx[t1], _ty[t1]);
    }

    public override void AppendSegment(Vec3 a, Vec3 b, SKPath path)
    {
        if (a.Dot(_toViewer) <= 0 || b.Dot(_toViewer) <= 0) return;
        ProjectPoint(a, out SKPoint pa);
        ProjectPoint(b, out SKPoint pb);
        path.MoveTo(pa);
        path.LineTo(pb);
    }
}

/// <summary>
/// Shared machinery for whole-world projections that are a function of (latitude, longitude).
/// Handles antimeridian wrapping and polar cells so subclasses only supply the formula.
///
/// Both supported projections have x linear in longitude for a fixed latitude, so a cached
/// per-triangle y and x-per-radian pair reduces projection to two flops -- no trigonometry.
/// </summary>
public abstract class PseudoCylindricalProjection : MapProjection
{
    /// <summary>Longitude placed at the centre of the map, radians.</summary>
    protected readonly double CentralLongitude;

    private double[] _tLat = Array.Empty<double>();
    private double[] _tLon = Array.Empty<double>();
    private float[] _tY = Array.Empty<float>();
    private float[] _tXPerRadian = Array.Empty<float>();

    protected PseudoCylindricalProjection(int width, int height, RenderOptions options)
        : base(width, height)
    {
        CentralLongitude = options.CameraLongitude * Math.PI / 180.0;
    }

    /// <summary>Projects a lat/lon pair. <paramref name="lon"/> is relative to the central meridian
    /// and may fall slightly outside -pi..pi when a shape straddles the seam.</summary>
    protected abstract SKPoint Forward(double lat, double lon);

    /// <summary>Canvas x at longitude zero.</summary>
    protected abstract float OriginX { get; }

    /// <summary>Splits the projection of one latitude into a constant y and an x-per-radian slope.</summary>
    protected abstract void ForwardParts(double lat, out float y, out float xPerRadian);

    public override void Prepare(SphereMesh mesh)
    {
        int count = mesh.TriangleCount;
        if (_tLat.Length < count)
        {
            _tLat = new double[count];
            _tLon = new double[count];
            _tY = new float[count];
            _tXPerRadian = new float[count];
        }

        var lats = _tLat; var lons = _tLon; var ys = _tY; var slopes = _tXPerRadian;
        var centres = mesh.TriangleXyz;
        double central = CentralLongitude;

        Work.ForRanges(count, (from, to) =>
        {
            for (int t = from; t < to; t++)
            {
                Vec3 p = centres[t];
                double lat = p.Latitude;
                lats[t] = lat;
                lons[t] = WrapLongitude(p.Longitude - central);
                ForwardParts(lat, out ys[t], out slopes[t]);
            }
        });
    }

    public override bool ProjectPoint(Vec3 p, out SKPoint pt)
    {
        pt = Forward(p.Latitude, WrapLongitude(p.Longitude - CentralLongitude));
        return true;
    }

    public override bool AppendRing(ReadOnlySpan<int> triangles, SKPath path)
    {
        int n = triangles.Length;
        if (n < 3 || n > MaxRingVertices) return false;

        Span<double> lons = stackalloc double[MaxRingVertices];

        // Unwrap longitudes by accumulating small step-to-step deltas, so the ring stays
        // contiguous instead of jumping across the seam.
        double previousRaw = _tLon[triangles[0]];
        double firstRaw = previousRaw;
        lons[0] = previousRaw;
        double min = previousRaw, max = previousRaw, latSum = _tLat[triangles[0]];

        for (int i = 1; i < n; i++)
        {
            int t = triangles[i];
            double raw = _tLon[t];
            lons[i] = lons[i - 1] + WrapLongitude(raw - previousRaw);
            previousRaw = raw;
            latSum += _tLat[t];
            if (lons[i] < min) min = lons[i];
            if (lons[i] > max) max = lons[i];
        }

        // Total longitude wound while walking the ring. Zero for an ordinary cell, +-2pi for one
        // that encircles a pole -- which is the only case where sorting by longitude is correct.
        double winding = lons[n - 1] + WrapLongitude(firstRaw - previousRaw) - lons[0];
        if (Math.Abs(winding) > Math.PI)
        {
            AppendPolarRing(triangles, n, latSum / n >= 0, path);
            return true;
        }

        // Recentre so the shape sits near the middle of the map, then emit a wrapped copy if it
        // still pokes past an edge.
        double shift = -TwoPi * Math.Round((min + max) / 2 / TwoPi);
        if (shift != 0)
        {
            for (int i = 0; i < n; i++) lons[i] += shift;
            min += shift;
            max += shift;
        }

        EmitContour(triangles, lons, n, 0, path);
        if (min < -Math.PI) EmitContour(triangles, lons, n, TwoPi, path);
        if (max > Math.PI) EmitContour(triangles, lons, n, -TwoPi, path);
        return true;
    }

    private void EmitContour(ReadOnlySpan<int> triangles, ReadOnlySpan<double> lons, int n, double offset, SKPath path)
    {
        float originX = OriginX;
        for (int i = 0; i < n; i++)
        {
            int t = triangles[i];
            float x = originX + (float)(_tXPerRadian[t] * (lons[i] + offset));
            if (i == 0) path.MoveTo(x, _tY[t]); else path.LineTo(x, _tY[t]);
        }
        path.Close();
    }

    /// <summary>
    /// A cell containing a pole becomes a band across the top or bottom of the map: sort its
    /// vertices by longitude and close the ring through the two polar corners.
    /// </summary>
    private void AppendPolarRing(ReadOnlySpan<int> triangles, int n, bool north, SKPath path)
    {
        Span<int> order = stackalloc int[MaxRingVertices];
        for (int i = 0; i < n; i++) order[i] = triangles[i];

        // Insertion sort by longitude; n is at most a dozen.
        for (int i = 1; i < n; i++)
        {
            int key = order[i];
            double keyLon = _tLon[key];
            int j = i - 1;
            while (j >= 0 && _tLon[order[j]] > keyLon) { order[j + 1] = order[j]; j--; }
            order[j + 1] = key;
        }

        double poleLat = north ? Math.PI / 2 : -Math.PI / 2;
        float originX = OriginX;

        path.MoveTo(Forward(poleLat, -Math.PI));
        for (int i = 0; i < n; i++)
        {
            int t = order[i];
            path.LineTo(originX + (float)(_tXPerRadian[t] * _tLon[t]), _tY[t]);
        }
        path.LineTo(Forward(poleLat, Math.PI));
        path.Close();
    }

    public override void AppendTriangleEdge(int t0, int t1, SKPath path)
    {
        double lonA = _tLon[t0];
        double lonB = lonA + WrapLongitude(_tLon[t1] - lonA);

        double shift = -TwoPi * Math.Round((lonA + lonB) / 2 / TwoPi);
        lonA += shift;
        lonB += shift;

        float originX = OriginX;
        float ax = originX + (float)(_tXPerRadian[t0] * lonA);
        float bx = originX + (float)(_tXPerRadian[t1] * lonB);
        path.MoveTo(ax, _tY[t0]);
        path.LineTo(bx, _tY[t1]);

        double min = Math.Min(lonA, lonB), max = Math.Max(lonA, lonB);
        if (min < -Math.PI)
        {
            path.MoveTo(originX + (float)(_tXPerRadian[t0] * (lonA + TwoPi)), _tY[t0]);
            path.LineTo(originX + (float)(_tXPerRadian[t1] * (lonB + TwoPi)), _tY[t1]);
        }
        else if (max > Math.PI)
        {
            path.MoveTo(originX + (float)(_tXPerRadian[t0] * (lonA - TwoPi)), _tY[t0]);
            path.LineTo(originX + (float)(_tXPerRadian[t1] * (lonB - TwoPi)), _tY[t1]);
        }
    }

    public override void AppendSegment(Vec3 a, Vec3 b, SKPath path)
    {
        double lonA = WrapLongitude(a.Longitude - CentralLongitude);
        double lonB = lonA + WrapLongitude(b.Longitude - CentralLongitude - lonA);
        double latA = a.Latitude, latB = b.Latitude;

        double shift = -TwoPi * Math.Round((lonA + lonB) / 2 / TwoPi);
        lonA += shift;
        lonB += shift;

        path.MoveTo(Forward(latA, lonA));
        path.LineTo(Forward(latB, lonB));

        double min = Math.Min(lonA, lonB), max = Math.Max(lonA, lonB);
        if (min < -Math.PI)
        {
            path.MoveTo(Forward(latA, lonA + TwoPi));
            path.LineTo(Forward(latB, lonB + TwoPi));
        }
        else if (max > Math.PI)
        {
            path.MoveTo(Forward(latA, lonA - TwoPi));
            path.LineTo(Forward(latB, lonB - TwoPi));
        }
    }
}

/// <summary>Plate carree: x is proportional to longitude, y to latitude.</summary>
public sealed class EquirectangularProjection : PseudoCylindricalProjection
{
    private readonly float _left, _top, _mapWidth, _mapHeight;

    public EquirectangularProjection(int width, int height, RenderOptions options)
        : base(width, height, options)
    {
        // Keep the canonical 2:1 aspect and letterbox inside the canvas.
        float w = Math.Min(width, height * 2f);
        _mapWidth = w;
        _mapHeight = w / 2f;
        _left = (width - w) / 2f;
        _top = (height - _mapHeight) / 2f;
    }

    protected override float OriginX => _left + _mapWidth * 0.5f;

    protected override void ForwardParts(double lat, out float y, out float xPerRadian)
    {
        y = _top + (float)((0.5 - lat / Math.PI) * _mapHeight);
        xPerRadian = (float)(_mapWidth / TwoPi);
    }

    protected override SKPoint Forward(double lat, double lon)
        => new(
            _left + (float)((lon / Math.PI + 1) * 0.5 * _mapWidth),
            _top + (float)((0.5 - lat / Math.PI) * _mapHeight));

    public override SKPath CreateOutline()
    {
        var path = new SKPath();
        path.AddRect(new SKRect(_left, _top, _left + _mapWidth, _top + _mapHeight));
        return path;
    }
}

/// <summary>Mollweide: equal-area, so continent sizes compare honestly.</summary>
public sealed class MollweideProjection : PseudoCylindricalProjection
{
    private static readonly double Sqrt2 = Math.Sqrt(2.0);
    private readonly float _cx, _cy, _scale;

    public MollweideProjection(int width, int height, RenderOptions options)
        : base(width, height, options)
    {
        // Half-width is 2*sqrt(2)*R, half-height is sqrt(2)*R.
        double byWidth = width / (4 * Sqrt2);
        double byHeight = height / (2 * Sqrt2);
        _scale = (float)(Math.Min(byWidth, byHeight) * 0.98);
        _cx = width / 2f;
        _cy = height / 2f;
    }

    protected override float OriginX => _cx;

    protected override void ForwardParts(double lat, out float y, out float xPerRadian)
    {
        double theta = SolveTheta(lat);
        y = _cy - (float)(_scale * Sqrt2 * Math.Sin(theta));
        xPerRadian = (float)(_scale * (2 * Sqrt2 / Math.PI) * Math.Cos(theta));
    }

    protected override SKPoint Forward(double lat, double lon)
    {
        ForwardParts(lat, out float y, out float xPerRadian);
        return new SKPoint(_cx + (float)(xPerRadian * lon), y);
    }

    /// <summary>Newton solve of 2*theta + sin(2*theta) = pi*sin(lat).</summary>
    private static double SolveTheta(double lat)
    {
        double target = Math.PI * Math.Sin(Math.Clamp(lat, -Math.PI / 2, Math.PI / 2));
        double theta = lat;
        for (int i = 0; i < 8; i++)
        {
            double denom = 2 + 2 * Math.Cos(2 * theta);
            if (Math.Abs(denom) < 1e-12) break;
            double delta = -(2 * theta + Math.Sin(2 * theta) - target) / denom;
            theta += delta;
            if (Math.Abs(delta) < 1e-12) break;
        }
        return theta;
    }

    public override SKPath CreateOutline()
    {
        var path = new SKPath();
        path.AddOval(new SKRect(
            _cx - _scale * (float)(2 * Sqrt2), _cy - _scale * (float)Sqrt2,
            _cx + _scale * (float)(2 * Sqrt2), _cy + _scale * (float)Sqrt2));
        return path;
    }
}
