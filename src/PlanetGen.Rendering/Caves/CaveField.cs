using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

/// <summary>
/// Where the planet's caves are.
///
/// Spots are strewn over the whole sphere, one to a few square kilometres, the same ones whoever asks
/// and in whatever order. Around each the drawn ground is searched for the best place of the kind that
/// belongs in that country, and a cave is laid out into the hill there. Most spots have no such place
/// and hold nothing. The ground each spot is judged by is made for that spot and not taken from what
/// the camera happens to have loaded, so a cave does not depend on the way one came.
/// </summary>
public sealed class CaveField
{
    /// <summary>One spot to a square this wide, metres.</summary>
    public const double Spacing = 2200;

    /// <summary>How far from its spot a cave's mouth may lie, metres.</summary>
    public const double Search = 440;

    private readonly SurfaceQuery _surface;
    private readonly SettledLand? _land;
    private readonly int _seed;

    public CaveField(int seed, SurfaceQuery surface, SettledLand? land)
    {
        _seed = seed * 31 + 7;
        _surface = surface;
        _land = land;
    }

    public IEnumerable<(Vec3 At, long Key)> Spots(Vec3 around, double metres) => Geo.Strewn(around, metres, Spacing, _seed);

    /// <summary>Places on rocky coast, roughly nearest first, found by looking round in ever wider rings.</summary>
    public IEnumerable<Vec3> RockyCoast(Vec3 from, double within)
    {
        for (double r = 0; r < within;)
        {
            double step = Math.Clamp(r * 0.03, 1500, 20_000);
            int around = Math.Max(1, (int)(2 * Math.PI * r / step));
            for (int i = 0; i < around; i++)
            {
                Vec3 at = Geo.Offset(from, i * 2 * Math.PI / around + r, r);
                _surface.ElevationAt(at, 6, out double coast, out double rocky);
                if (Math.Abs(coast) < 1200 && rocky > 0.6) yield return at;
            }
            r += step;
        }
    }

    /// <summary>
    /// Whether a spot is worth looking at closely. Cheap, and wrong only on the generous side: it
    /// throws out open sea and featureless plains, which are most of the planet.
    /// </summary>
    public bool Promising(Vec3 at)
    {
        const double octaves = 9;
        double unit = 9000.0 * 2.5;
        double z = _surface.ElevationAt(at, octaves, out double coast, out double rocky) * unit;
        if (z < -150 || coast < -900) return false;
        if (Math.Abs(coast) < 900) return true;
        double low = z, high = z;
        for (int i = 0; i < 6; i++)
        {
            double h = _surface.ElevationAt(Geo.Offset(at, i * Math.PI / 3, i % 2 == 0 ? 170 : 400), octaves) * unit;
            low = Math.Min(low, h);
            high = Math.Max(high, h);
        }
        return high - low > 45 || Volcanic(at) || (z > 12 && _surface.Lithology(at) < Limestone);
    }

    private const double Limestone = -0.17;

    private bool Volcanic(Vec3 at) => _surface.Landmarks.Near(at).Any(m => m.IsVolcanic && m.Kind != Core.Generation.LandmarkKind.CinderCone
                                                                           && Geo.Meters(m.Center, at) is var d && d < m.Radius * 0.8 && d > m.Crater * 1.4);

    /// <summary>The cave at a spot, or null.</summary>
    public async Task<Cave?> Settle(Vec3 spot, long key, IGroundSurvey survey)
    {
        if (!Promising(spot)) return null;
        GroundTile wide = await survey.Wide(spot);
        var works = WorksNear(spot, Search + 260, out var homes, out var waters);
        // River valleys are cut into the ground as well, and their walls are where gorge caves belong.
        List<Earthwork> valleys = works.Where(w => w.Kind == EarthworkKind.River).ToList(), others = works.Where(w => w.Kind != EarthworkKind.River).ToList();
        double Chance(int salt) => Geo.Hash(key, _seed, 100 + salt);

        bool limestone = _surface.Lithology(spot) < Limestone, volcanic = Volcanic(spot);
        var tries = new List<(CaveKind Kind, double E, double N)>();
        void Add(CaveKind kind, IEnumerable<Place> places) => tries.AddRange(places.Select(p => (kind, p.E, p.N)));
        if (Chance(1) < 0.85) Add(CaveKind.SeaCave, Faces(wide, key, true).Take(5));
        if (tries.Count == 0 && waters.Count > 0 && Chance(3) < 0.55)
            Add(CaveKind.Gorge, Faces(Worked(wide, valleys), key, false).Where(f => InGorge(f, waters, wide, valleys)).Take(6));
        if (tries.Count == 0 && volcanic && Chance(2) < 0.28) Add(CaveKind.LavaTube, Open(wide, key, 0.65).Take(5));
        if (tries.Count == 0 && !volcanic)
        {
            if (limestone && Chance(4) < 0.55) Add(CaveKind.Limestone, Faces(wide, key, false).Take(6));
            else if (Chance(5) < 0.20) Add(CaveKind.Hillside, Faces(wide, key, false).Take(6));
            if (limestone && Chance(6) < 0.45) Add(CaveKind.Sinkhole, Open(wide, key, 0.16).Take(4));
        }

        int attempt = 0;
        foreach (var (kind, e, n) in tries)
        {
            Vec3 at = wide.ToWorld(e, n);
            if (homes.Any(h => Geo.Meters(h.At, at) < h.Radius)) continue;
            var raw = new TileGround(await survey.Close(at));
            IGround natural = raw, dug = raw;
            if (valleys.Count > 0) dug = new WorkedGround(raw, valleys);
            if (kind == CaveKind.Gorge) natural = dug;
            if (kind != CaveKind.SeaCave && natural.At(at, 1).HeightMeters < 4) continue;
            IGround all = others.Count > 0 ? new WorkedGround(dug, others) : dug;
            Cave? cave = CavePlanner.Lay(key, kind, raw.Tile, all, p => Math.Abs(all.At(p, 1).HeightMeters - natural.At(p, 1).HeightMeters) < 0.3,
                                         unchecked((int)(key * 7919 + _seed + attempt++)));
            if (cave != null) return cave;
        }
        return null;
    }

    // ---------------------------------------------------------------- finding a place

    private readonly record struct Place(double E, double N, double Score);

    /// <summary>The feet of steep slopes, best first and well apart. At sea: of cliffs with their feet in the water.</summary>
    private static IEnumerable<Place> Faces(GroundTile tile, long key, bool sea)
    {
        var found = new List<Place>();
        const double step = 8;
        for (double e = -Search; e <= Search; e += step)
            for (double n = -Search; n <= Search; n += step)
            {
                var here = tile.Country(e, n);
                if (sea ? here.Coast is < -3 or > 9 || here.Rocky < 0.5 : here.Coast is > -300 and < 60 && here.Rocky > 0.2) continue;
                if (here.Heat > 0.05 || !CavePlanner.Face(tile.At, e, n, 8, sea, out double score, out _)) continue;
                found.Add(new Place(e, n, score + 5 * Geo.Hash(key, (long)(e + 5000), (long)(n + 5000))));
            }
        return Apart(found);
    }

    /// <summary>Open ground no steeper than this, in no order but the spot's own.</summary>
    private static IEnumerable<Place> Open(GroundTile tile, long key, double steepest)
    {
        var found = new List<Place>();
        for (int i = 0; i < 60; i++)
        {
            double e = (Geo.Hash(key, i, 21) * 2 - 1) * Search, n = (Geo.Hash(key, i, 22) * 2 - 1) * Search;
            double z = tile.At(e, n), east = tile.At(e + 14, n) - tile.At(e - 14, n), north = tile.At(e, n + 14) - tile.At(e, n - 14);
            var here = tile.Country(e, n);
            if (z < 14 || here.Coast is > -300 and < 80 || here.Heat > 0.02) continue;
            double slope = Math.Sqrt(east * east + north * north) / 28;
            if (slope > steepest) continue;
            found.Add(new Place(e, n, 60 - i + 20 * slope / steepest));
        }
        return Apart(found);
    }

    private static IEnumerable<Place> Apart(List<Place> found)
    {
        var taken = new List<Place>();
        foreach (Place p in found.OrderByDescending(p => p.Score))
        {
            if (taken.Any(t => Math.Abs(t.E - p.E) < 70 && Math.Abs(t.N - p.N) < 70)) continue;
            taken.Add(p);
            yield return p;
            if (taken.Count > 8) yield break;
        }
    }

    // ---------------------------------------------------------------- neighbours

    /// <summary>The same square with valleys cut into it, coarser, since each height has to be worked out.</summary>
    private static GroundTile Worked(GroundTile tile, List<Earthwork> valleys)
    {
        const double step = 8;
        int side = (int)(2 * (Search + 48) / step);
        var ground = new WorkedGround(new TileGround(tile), valleys);
        var heights = new float[side * side];
        for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
                heights[j * side + i] = (float)ground.At(tile.ToWorld((i + 0.5 - side * 0.5) * step, (j + 0.5 - side * 0.5) * step), 1).HeightMeters;
        return new GroundTile(tile.Centre, side, step, heights, null);
    }

    /// <summary>Above a river, close to it, and not so high that it is a hill with a river at its foot.</summary>
    private static bool InGorge(Place f, List<(Vec3 At, double Level, double Half)> waters, GroundTile tile, List<Earthwork> valleys)
    {
        Vec3 at = tile.ToWorld(f.E, f.N);
        double level = new WorkedGround(new TileGround(tile), valleys).At(at, 1).HeightMeters;
        return waters.Any(w => Geo.Meters(w.At, at) is var d && d > w.Half + 8 && d < w.Half + 330 && level - w.Level is > 1.2 and < 110);
    }

    private List<Earthwork> WorksNear(Vec3 at, double reach, out List<(Vec3 At, double Radius)> homes, out List<(Vec3 At, double Level, double Half)> waters)
    {
        (homes, waters) = (new(), new());
        var works = new List<Earthwork>();
        if (_land == null) return works;
        LocalWorks local = _land.Around(at, reach + 600);
        works.AddRange(local.Earthworks);
        foreach (Channel c in local.Channels)
            for (int i = 0; i < c.Points.Length; i++)
                if (!c.Drowned[i] && Geo.Meters(c.Points[i], at) < reach) waters.Add((c.Points[i], c.Level[i], c.HalfWidth[i]));
        foreach (Holding h in _land.Country.Near(at, reach + 600))
        {
            works.AddRange(h.Earthworks);
            homes.Add((h.Place.Position, h.Place.BuiltRadius + 220));
        }
        foreach (var t in _land.Towns.Near(at, reach + 1500))
        {
            works.AddRange(t.Earthworks);
            homes.Add((t.Place.Position, t.Place.BuiltRadius * 1.6 + 220));
        }
        return works.Where(w => Geo.Meters((w.A + w.B).Normalized(), at) < w.Extent + reach).ToList();
    }

    private sealed class TileGround(GroundTile tile) : IGround
    {
        public GroundTile Tile => tile;

        public GroundPoint At(Vec3 direction, double detailMeters)
        {
            var (e, n) = tile.ToTile(direction);
            return new GroundPoint(tile.At(e, n), 0, 0);
        }
    }
}
