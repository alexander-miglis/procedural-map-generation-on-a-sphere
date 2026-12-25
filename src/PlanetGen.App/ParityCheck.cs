using System.Globalization;
using System.Text;
using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;

namespace PlanetGen.App;

/// <summary>
/// Reads heights back from the graphics card and works the same places out in C#. The two are
/// written twice, in GLSL and in C#, and everything that stands on the ground depends on their
/// being the same. Set PLANETGEN_PARITY=1 for a headless probe to have this in its report.
/// </summary>
internal static class ParityCheck
{
    private sealed class Natural(SurfaceQuery query, double octaves, double unit) : IGround
    {
        public GroundPoint At(Vec3 direction, double detailMeters)
        {
            double h = query.ElevationAt(direction, octaves, out double coast, out double rocky);
            return new GroundPoint(h * unit, coast, rocky);
        }
    }

    public static string Run(HeightPyramid pyramid, GroundLayer? layer, Planet planet, RenderOptions options, Vec3 camera,
                             Vec3 east, Vec3 north, double detailFrequency, double unit)
    {
        const int Points = 1500;
        var query = new SurfaceQuery(planet, options, options.RiverThreshold);
        var works = layer?.Shaped ?? Array.Empty<Earthwork>();
        var report = new StringBuilder();
        // Coarser levels widen rivers and leave out roads, so there only untouched ground can be compared.
        foreach (int level in new[] { 0, 1, 2, 3, 5, 8, 11 })
        {
            float[] drawn = pyramid.ReadLevel(level);
            if (drawn.Length == 0) continue;
            double octaves = Math.Max(0, Math.Log2(0.5 / (HeightPyramid.SpacingOf(level) * detailFrequency)));
            var natural = new Natural(query, octaves, unit);
            var worked = new WorkedGround(natural, works);
            var random = new Random(level + 1);
            var at = Enumerable.Range(0, Points).Select(_ => (X: random.Next(HeightPyramid.Res), Y: random.Next(HeightPyramid.Res))).ToArray();
            var off = new (double Off, bool Touched, Vec3 At)[Points];
            Parallel.For(0, Points, i =>
            {
                Vec3 p = pyramid.PlaceOf(level, at[i].X, at[i].Y, camera, east, north);
                double plain = natural.At(p, 0).HeightMeters, here = worked.At(p, 0).HeightMeters;
                off[i] = (drawn[at[i].Y * HeightPyramid.Res + at[i].X] * unit - here, Math.Abs(here - plain) > 0.001, p);
            });
            foreach (bool touched in new[] { false, true })
            {
                var some = off.Where(o => o.Touched == touched).OrderBy(o => Math.Abs(o.Off)).ToArray();
                if (some.Length == 0 || (touched && level > 3)) continue;
                var worst = some[^1];
                double lat = Math.Asin(worst.At.Z) * 180 / Math.PI, lon = Math.Atan2(worst.At.Y, worst.At.X) * 180 / Math.PI;
                report.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"parity level {level} ({HeightPyramid.SpacingOf(level) * Geo.Radius:0.0} m) {(touched ? "worked " : "natural")}: {some.Length} points, off by median {Math.Abs(some[some.Length / 2].Off):0.000}, 99 in 100 under {Math.Abs(some[some.Length * 99 / 100].Off):0.000}, worst {worst.Off:0.00} m at {lat:0.00000} {lon:0.00000}"));
            }
        }
        return report.ToString();
    }
}
