using PlanetGen.Core.Civilization;
using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Landscape;

/// <summary>What about the spot made somebody build there, or kept others from clearing it away.</summary>
public enum RuinSetting : byte { Plain, Hilltop, Spur, Pass, Valley, ValleyHead, LakeShore, Shore, SeaCliff, Islet, Forest, Moor, Desert }

/// <summary>A place older people left, as it lies there now.</summary>
/// <param name="At">Its middle.</param>
/// <param name="Facing">The way its gate looks, radians clockwise from north.</param>
/// <param name="Extent">Radius of a circle about the middle with everything in it, metres.</param>
/// <param name="Gate">Outside the gate, where the way to it arrives.</param>
/// <param name="Walks">The paths within, from the gate on.</param>
public sealed record RuinSite(long Id, RuinStyle Style, RuinPlan Plan, RuinSetting Setting, string Name, string Note,
                              Vec3 At, double Level, double Facing, double Extent, Vec3 Gate, Culture Culture, int Seed,
                              IReadOnlyList<Placement> Pieces, IReadOnlyList<Carriageway> Walks,
                              IReadOnlyList<Earthwork> Earthworks, IReadOnlyList<Patch> Grounds);

/// <summary>
/// Where ancient ruins are found: in odd places, for whatever stood in a good one has long been carted
/// off for barns. Chance strews points over the planet, a day's walk apart; whether there is anything
/// near one depends on the climate and on who has lived there, and where exactly on the lie of the land.
/// Each is looked for the first time somebody comes near.
/// </summary>
public sealed class Ruins
{
    /// <summary>Between the points, and how far from its point a ruin may be, metres.</summary>
    private const double Cell = 13_000, Astray = 5200;

    /// <summary>Two of them are at least this far apart, metres.</summary>
    private const double Apart = 1800;

    private readonly Civilization.Civilization _people;
    private readonly IGround _ground;
    private readonly RiverNetwork _rivers;
    private readonly RoadNetwork _roads;
    private readonly SphereIndex<Landmark> _marks = new(60_000);
    private readonly SphereIndex<Settlement> _towns = new(100_000);
    private readonly Dictionary<long, Lazy<RuinSite?>> _known = new();
    private readonly int _seed;

    /// <summary>Who lives round about. It needs to know of the ruins as well, so it comes and says so.</summary>
    internal Countryside Country { get; set; } = null!;

    public Ruins(Civilization.Civilization people, IGround ground, RiverNetwork rivers, RoadNetwork roads)
    {
        (_people, _ground, _rivers, _roads) = (people, ground, rivers, roads);
        _seed = people.Planet.Options.Seed;
        foreach (Landmark m in people.Planet.Landmarks)
            if (m.IsVolcanic || m is { AtSea: true, Kind: LandmarkKind.Island, Radius: > 90 and < 1800 }) _marks.Add(m.Center, m);
        foreach (Settlement s in people.Settlements) _towns.Add(s.Position, s);
    }

    /// <summary>The ruins within a distance.</summary>
    public List<RuinSite> Near(Vec3 p, double meters)
    {
        // Somewhat farther, for the neighbours that decide whether there is room.
        var cells = Geo.Strewn(p, meters + Apart + Astray, Cell, _seed ^ 0x7281).ToArray();
        var sites = new Lazy<RuinSite?>[cells.Length];
        lock (_known)
            for (int i = 0; i < cells.Length; i++)
            {
                var (at, key) = cells[i];
                if (!_known.TryGetValue(key, out Lazy<RuinSite?>? site)) _known[key] = site = new Lazy<RuinSite?>(() => Search(at, key));
                sites[i] = site;
            }
        Lazy<RuinSite?>[] unseen = sites.Where(s => !s.IsValueCreated).ToArray();
        if (unseen.Length > 1) Parallel.ForEach(unseen, s => _ = s.Value);
        var found = sites.Select(s => s.Value).OfType<RuinSite>().ToList();
        return found.Where(s => Geo.Meters(s.At, p) <= meters && !found.Any(o => Crowds(o, s))).OrderBy(s => s.Id).ToList();
    }

    /// <summary>Of two that are too close the larger stays.</summary>
    private static bool Crowds(RuinSite o, RuinSite s)
        => o.Id != s.Id && (o.Extent, o.Id).CompareTo((s.Extent, s.Id)) > 0 && Geo.Meters(o.At, s.At) < Apart;

    /// <summary>The nearest one that somebody wants to see, or null if there is none within some hundreds of kilometres.</summary>
    public RuinSite? Nearest(Vec3 p, Func<RuinSite, bool> wanted)
    {
        for (double reach = 9000; reach < 700_000; reach *= 1.6)
        {
            RuinSite? best = null;
            foreach (RuinSite s in Near(p, reach))
                if (wanted(s) && (best == null || Geo.Meters(s.At, p) < Geo.Meters(best.At, p))) best = s;
            if (best != null) return best;
        }
        return null;
    }

    // ---------------------------------------------------------------- the lie of the land

    /// <summary>A spot and what is round it.</summary>
    /// <param name="Prominence">How far it stands above the ring round it, metres a metre of that ring's radius; negative in a hollow.</param>
    /// <param name="Slope">Of the ground as a whole.</param>
    /// <param name="Downhill">Which way that falls, radians clockwise from north.</param>
    /// <param name="Rough">How far the ring strays from an even slope, metres a metre.</param>
    /// <param name="Sea">Eighths of the ring that are under water.</param>
    /// <param name="Seaward">Which way those lie.</param>
    /// <param name="Pass">Higher ground on two opposite sides and lower on the other two.</param>
    /// <param name="Lake">Metres to the nearest lake's shore.</param>
    /// <param name="Odd">On the edge of something, where a ruin is worth more than in the middle of a field.</param>
    internal readonly record struct Lie(Vec3 At, double Height, double Prominence, double Slope, double Downhill, double Rough,
                                        int Sea, double Seaward, bool Pass, double Lake, bool Island = false, bool Odd = false);

    private Lie Look(Vec3 at, double around, double detail)
    {
        Span<double> ring = stackalloc double[8];
        double here = _ground.At(at, detail).HeightMeters, sum = 0, gx = 0, gy = 0, sx = 0, sy = 0;
        int sea = 0;
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4, h = ring[i] = _ground.At(Geo.Offset(at, a, around), detail).HeightMeters;
            if (h < 0.3)
            {
                sea++;
                sx += Math.Sin(a);
                sy += Math.Cos(a);
            }
            sum += h;
            gx += h * Math.Sin(a);
            gy += h * Math.Cos(a);
        }
        double mean = sum / 8, east = gx / 4, north = gy / 4, rough = Math.Abs(here - mean);
        for (int i = 0; i < 8; i++) rough = Math.Max(rough, Math.Abs(ring[i] - mean - east * Math.Sin(i * Math.PI / 4) - north * Math.Cos(i * Math.PI / 4)));
        double highest = double.MinValue, lowest = double.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            double pair = Math.Min(ring[i], ring[i + 4]), other = Math.Max(ring[(i + 2) % 8], ring[(i + 6) % 8]);
            if (pair - other > highest - lowest) (highest, lowest) = (pair, other);
        }
        return new Lie(at, here, (here - mean) / around, Math.Sqrt(east * east + north * north) / around, Math.Atan2(-east, -north), rough / around,
                       sea, Math.Atan2(sx, sy), highest - here > 0.035 * around && here - lowest > 0.035 * around, double.PositiveInfinity);
    }

    private double LakeGap(Vec3 p)
    {
        double gap = double.PositiveInfinity;
        foreach (Mere lake in _rivers.LakesNear(p, 1500))
        {
            var (x, y) = new LocalFrame(lake.Center).ToLocal(p);
            gap = Math.Min(gap, Math.Abs(Math.Sqrt(x * x + y * y) - lake.Radius * Earthwork.Outline(Math.Atan2(y, x), lake.Seed)));
        }
        return gap;
    }

    // ---------------------------------------------------------------- what is built where

    /// <param name="Share">How often, among those of its style.</param>
    /// <param name="Radius">Room it needs, metres.</param>
    /// <param name="Likes">How well a spot suits it; it will not have one that scores nothing.</param>
    private sealed record Kind(RuinPlan Plan, RuinStyle Style, double Share, double Radius, Func<Lie, double> Likes);

    private static double Even(in Lie l, double steepest) => l.Sea > 0 ? -1 : 1 - (l.Slope + 0.7 * l.Rough) / steepest;

    /// <summary>On top of something.</summary>
    private static double High(in Lie l) => 9 * l.Prominence + (l.Sea is > 0 and < 7 && l.Height > 18 ? 0.5 : 0) + (l.Pass ? 0.35 : 0) + (l.Island ? 0.4 : 0) - 0.8 * l.Slope - 0.12;

    private static readonly Kind[] Kinds =
    {
        new(RuinPlan.TempleCity, RuinStyle.Desert, 0.08, 190, l => Even(l, 0.045)),
        new(RuinPlan.PyramidField, RuinStyle.Desert, 0.13, 120, l => Even(l, 0.05)),
        new(RuinPlan.DesertTemple, RuinStyle.Desert, 0.20, 60, l => Even(l, 0.08)),
        new(RuinPlan.SteppedTomb, RuinStyle.Desert, 0.13, 45, l => Even(l, 0.10)),
        new(RuinPlan.RockTombs, RuinStyle.Desert, 0.16, 45, l => l.Sea > 2 ? -1 : 1 - Math.Abs(l.Slope - 0.30) / 0.17 - l.Rough),
        new(RuinPlan.Colossi, RuinStyle.Desert, 0.12, 26, l => Even(l, 0.14)),
        new(RuinPlan.LoneObelisk, RuinStyle.Desert, 0.09, 18, l => Even(l, 0.2) + 2 * l.Prominence),
        new(RuinPlan.LoneSphinx, RuinStyle.Desert, 0.09, 30, l => Even(l, 0.11)),

        new(RuinPlan.JungleCity, RuinStyle.Jungle, 0.08, 170, l => Even(l, 0.05)),
        new(RuinPlan.JungleTemple, RuinStyle.Jungle, 0.22, 60, l => Even(l, 0.09) - 2 * l.Prominence),
        new(RuinPlan.JunglePyramid, RuinStyle.Jungle, 0.24, 45, l => Even(l, 0.10)),
        new(RuinPlan.StoneHeads, RuinStyle.Jungle, 0.14, 34, l => 0.3 - l.Slope * 2 + (l.Sea is > 0 and < 6 ? 0.7 : 0) + (l.Island ? 0.4 : 0)),
        new(RuinPlan.Stelae, RuinStyle.Jungle, 0.17, 16, l => 0.6 - l.Slope * 3 + (l.Lake < 400 ? 0.3 : 0) + (l.Pass ? 0.3 : 0)),
        new(RuinPlan.LostGate, RuinStyle.Jungle, 0.15, 30, l => 0.5 - l.Slope * 4 + (l.Pass ? 0.5 : 0) - 2 * l.Prominence),

        new(RuinPlan.GreatCastle, RuinStyle.Castle, 0.08, 95, l => High(l) - 0.10),
        new(RuinPlan.Castle, RuinStyle.Castle, 0.34, 50, l => High(l) - 0.06),
        new(RuinPlan.Tower, RuinStyle.Castle, 0.22, 20, l => High(l) + 0.04),
        new(RuinPlan.Abbey, RuinStyle.Castle, 0.18, 70, l => Even(l, 0.09) - 5 * l.Prominence + (l.Lake < 700 ? 0.4 : 0)),
        new(RuinPlan.Chapel, RuinStyle.Castle, 0.18, 20, l => 0.4 - 3 * l.Slope + (l.Lake < 500 ? 0.4 : 0) + (l.Island ? 0.7 : 0) + 3 * Math.Abs(l.Prominence)),

        new(RuinPlan.AntiqueCity, RuinStyle.Antique, 0.08, 170, l => Even(l, 0.05)),
        new(RuinPlan.HillTemple, RuinStyle.Antique, 0.30, 40, l => 0.25 + 6 * l.Prominence - 2.5 * l.Slope + (l.Sea is > 0 and < 6 && l.Height > 12 ? 0.7 : 0)),
        new(RuinPlan.Theatre, RuinStyle.Antique, 0.15, 48, l => l.Sea > 2 ? -1 : 0.9 - Math.Abs(l.Slope - 0.07) / 0.06 - 2 * l.Rough),
        new(RuinPlan.Aqueduct, RuinStyle.Antique, 0.16, 130, l => Even(l, 0.06)),
        new(RuinPlan.Columns, RuinStyle.Antique, 0.31, 24, l => 0.4 - 3 * l.Slope + 3 * l.Prominence + (l.Sea is > 0 and < 6 ? 0.4 : 0)),

        new(RuinPlan.Henge, RuinStyle.North, 0.08, 150, l => Even(l, 0.08) + l.Prominence),
        new(RuinPlan.StoneRing, RuinStyle.North, 0.22, 40, l => Even(l, 0.13) + 4 * l.Prominence),
        new(RuinPlan.Barrows, RuinStyle.North, 0.20, 70, l => Even(l, 0.15) + 4 * l.Prominence),
        new(RuinPlan.Dolmens, RuinStyle.North, 0.20, 18, l => 0.5 - 2.5 * l.Slope + 3 * l.Prominence),
        new(RuinPlan.ShipSetting, RuinStyle.North, 0.13, 36, l => 0.3 - 4 * l.Slope + (l.Sea is > 0 and < 6 ? 0.7 : 0) + (l.Lake < 600 ? 0.4 : 0)),
        new(RuinPlan.RuneStones, RuinStyle.North, 0.17, 14, l => 0.4 - 2.5 * l.Slope + (l.Pass ? 0.5 : 0) + (l.Sea is > 0 and < 5 ? 0.3 : 0)),
    };

    /// <summary>How likely each style is in a climate, among a people; and how likely there is anything.</summary>
    private double Styles(int region, double t, double toTown, Span<double> weight)
    {
        Planet planet = _people.Planet;
        double m = planet.RegionMoisture[region];
        if (t < 0.10 || planet.RegionBiome[region] is Biome.Ice or Biome.Snow or Biome.SeaIce) return 0;
        double hot = Geo.Smooth(0.32, 0.48, t), dry = 1 - Geo.Smooth(0.21, 0.35, m), damp = Geo.Smooth(0.48, 0.62, m), torrid = Geo.Smooth(0.68, 0.80, t);
        double cold = 1 - Geo.Smooth(0.24, 0.38, t), desert = hot * dry, jungle = torrid * damp;
        // Where nobody has lived for long there was nobody to build a castle against.
        double settled = 1 - Geo.Smooth(50_000, 140_000, toTown), mild = Math.Max(0, 1 - cold - desert - jungle);
        int realm = _people.RegionRealm[region];
        double manner = realm < 0 ? 0 : _people.Realms[realm].Culture switch { Culture.Iberian => 0.18, Culture.French => 0.04, Culture.Slavic => -0.08, Culture.English => -0.14, _ => -0.24 };
        double antique = Math.Clamp(0.5 + 1.6 * (t - 0.58) + 0.8 * (0.45 - m) + manner, 0.04, 0.94);
        weight[(int)RuinStyle.Desert] = desert;
        weight[(int)RuinStyle.Jungle] = jungle;
        weight[(int)RuinStyle.Antique] = mild * antique * (0.4 + 0.6 * settled);
        weight[(int)RuinStyle.Castle] = mild * (1 - antique) * settled + 0.35 * cold * settled;
        // Turf does not keep on a mound where it never rains.
        weight[(int)RuinStyle.North] = (cold + mild * (0.10 + 0.5 * (1 - settled) * (1 - antique)) * (1 - 0.8 * Geo.Smooth(0.48, 0.66, t))) * (1 - 0.95 * dry);
        double sum = 0;
        foreach (double w in weight) sum += w;
        for (int i = 0; i < weight.Length; i++) weight[i] /= Math.Max(sum, 1e-9);
        return (weight[0] * (0.62 + 0.28 * settled) + weight[1] * 0.80 + (weight[2] + weight[3]) * 0.55 + weight[4] * 0.45) * Geo.Smooth(0.10, 0.17, t);
    }

    /// <summary>How warm it is at a height, 0..1: a region has one temperature, but its hills are colder than its valleys.</summary>
    private double Warmth(int region, double height)
    {
        Planet planet = _people.Planet;
        return planet.RegionTemperature[region] - planet.Options.TemperatureLapseRate * (Math.Max(0, height) / 9000 - Math.Max(0, planet.RegionElevation[region]));
    }

    // ---------------------------------------------------------------- finding one

    private RuinSite? Search(Vec3 point, long key)
    {
        double Luck(int n) => Geo.Hash(key, _seed, n);
        int region = Country.RegionAt(point);
        Settlement? town = _towns.Near(point, 150_000).OrderBy(x => x.Meters).Select(x => x.Item).FirstOrDefault();
        double toTown = town == null ? double.PositiveInfinity : Geo.Meters(town.Position, point);
        Span<double> weight = stackalloc double[5];
        if (Luck(701) >= Styles(region, Warmth(region, _ground.At(point, 300).HeightMeters), toTown, weight)) return null;

        // A look about, a kilometre at a stride.
        const int Spots = 28;
        var marks = _marks.Near(point, Astray + 12_000).ToList();
        var spots = new Vec3[Spots];
        var heights = new double[Spots];
        Parallel.For(0, Spots, i =>
        {
            spots[i] = Geo.Offset(point, i * 2.39996 + 6.28 * Luck(702), (Astray - 900) * Math.Sqrt((i + 0.5) / Spots));
            heights[i] = _ground.At(spots[i], 120).HeightMeters;
        });
        var starts = new List<(Vec3 At, bool Island, bool Odd)>();
        for (int i = 0; i < Spots; i++) if (heights[i] >= 1.5) starts.Add((spots[i], false, false));
        foreach (var (at, m, meters) in marks)
            if (m.Kind == LandmarkKind.Island && meters < Astray - 300) starts.Add((at, true, true));
        Shores(spots, heights, starts);
        foreach (Mere lake in _rivers.LakesNear(point, Astray - 700).Take(4))
            for (int i = 0; i < 4; i++)
            {
                double a = 2 * Math.PI * (i + Luck(703)) / 4, r = lake.Radius * Earthwork.Outline(a, lake.Seed) + 50 + 40 * Luck(704 + i);
                Vec3 at = new LocalFrame(lake.Center).ToWorld(r * Math.Cos(a), r * Math.Sin(a));
                if (Geo.Meters(at, point) < Astray - 400) starts.Add((at, false, true));
            }
        var lies = new Lie[starts.Count];
        Parallel.For(0, starts.Count, i =>
        {
            var (at, island, odd) = starts[i];
            lies[i] = Look(at, 420, 120) with { Lake = LakeGap(at), Island = island, Odd = odd };
        });
        var land = lies.Where(l => l.Height >= 1.5 && Warmth(region, l.Height) > 0.12 && !marks.Any(m => m.Item.IsVolcanic && m.Item.Activity > 0.2 && Geo.Meters(m.At, l.At) < m.Item.Radius * 0.9)).ToList();
        if (land.Count == 0) return null;

        // The kinds in an order that chance decides, the common ones mostly first.
        var order = new List<(double Turn, Kind Kind)>();
        for (int i = 0; i < Kinds.Length; i++)
            if (weight[(int)Kinds[i].Style] * Kinds[i].Share is > 0.002 and var share) order.Add((Math.Pow(Luck(720 + i), 1 / share), Kinds[i]));
        int tries = 0;
        foreach (var (_, kind) in order.OrderByDescending(o => o.Turn))
        {
            var fits = land.Select((l, i) => (Lie: l, Score: kind.Likes(l) + (l.Odd ? 0.6 : 0) + 0.2 * Luck(800 + i))).Where(x => x.Score > -0.4).OrderByDescending(x => x.Score).Take(2);
            foreach (var (lie, _) in fits)
            {
                if (++tries > 9) return null;
                if (Settle(kind, lie, region, key) is { } site) return site;
            }
        }
        return null;
    }

    /// <summary>Where the land ends between a spot that is dry and the nearest that is not: some steps inland, on the beach or the cliff.</summary>
    private void Shores(Vec3[] spots, double[] heights, List<(Vec3 At, bool Island, bool Odd)> starts)
    {
        int found = 0;
        for (int i = 0; i < spots.Length && found < 5; i++)
        {
            if (heights[i] < 1.5) continue;
            int wet = -1;
            for (int j = 0; j < spots.Length; j++)
                if (heights[j] < -1 && Geo.Meters(spots[i], spots[j]) < 2400 && (wet < 0 || Geo.Meters(spots[i], spots[j]) < Geo.Meters(spots[i], spots[wet]))) wet = j;
            if (wet < 0) continue;
            Vec3 dry = spots[i], sea = spots[wet];
            while (Geo.Meters(dry, sea) > 25)
            {
                Vec3 half = (dry + sea).Normalized();
                if (_ground.At(half, 30).HeightMeters > 0.5) dry = half; else sea = half;
            }
            Vec3 back = spots[i] - dry;
            if (back.Length * Geo.Radius > 90) dry = (dry + back * (70 / (back.Length * Geo.Radius))).Normalized();
            starts.Add((dry, false, true));
            found++;
        }
    }

    /// <summary>From a likely stretch of country to the very spot, and what stands there.</summary>
    private RuinSite? Settle(Kind kind, Lie coarse, int region, long key)
    {
        double around = Math.Clamp(kind.Radius * 0.8, 24, 130), detail = Math.Clamp(around / 4, 8, 30);
        Lie Close(Vec3 at)
        {
            Lie near = Look(at, around, detail);
            // The sea shows only from farther off, and a pass does not show from within it.
            return near with { Sea = Math.Max(near.Sea, coarse.Sea), Lake = coarse.Lake, Pass = coarse.Pass, Island = coarse.Island, Odd = coarse.Odd };
        }
        double Worth(in Lie l) => l.Height < 2.5 ? -9 : kind.Likes(l);
        Lie best = Close(coarse.At);
        double most = Worth(best);
        foreach (double step in (ReadOnlySpan<double>)[260, 130, 60, 26])
        {
            if (step > 2.4 * around + 120) continue;
            Vec3 middle = best.At;
            for (int i = 0; i < 6; i++)
            {
                Lie l = Close(Geo.Offset(middle, i * Math.PI / 3 + step, step));
                if (Worth(l) is var worth && worth > most) (best, most) = (l, worth);
            }
        }
        if (most <= 0 || !Country.Free(best.At, kind.Radius)) return null;

        int seed = (int)(Geo.Hash(key, _seed, 760) * int.MaxValue);
        double sway = 0.3 * (Geo.Hash(seed, 1, 761) - 0.5);
        double facing = kind.Plan switch
        {
            RuinPlan.GreatCastle or RuinPlan.Castle => 0,
            RuinPlan.Abbey or RuinPlan.Chapel => 1.5 * Math.PI + sway,
            RuinPlan.RockTombs or RuinPlan.Theatre => best.Downhill,
            RuinPlan.HillTemple or RuinPlan.StoneHeads or RuinPlan.ShipSetting or RuinPlan.Columns when coarse.Sea > 0 => coarse.Seaward + sway,
            RuinPlan.HillTemple => 0.5 * Math.PI + sway,
            // Whoever built the others wanted them seen by those who come along the road, and it still runs where it did.
            _ => (Country.Roadward(best.At, 12_000) ?? coarse.Downhill) + sway
        };
        Culture culture = Country.CultureOf(region);
        RuinDraft? draft = null;
        List<Placement>? pieces = null;
        // On an islet the first way it might face can have its gate in the sea.
        foreach (double turn in (ReadOnlySpan<double>)[0, Math.PI / 2, -Math.PI / 2, Math.PI])
        {
            draft = new RuinDraft(best.At, seed, _roads.WetGround(best.At, kind.Radius * 1.5 + 60), kind.Style is not (RuinStyle.Desert or RuinStyle.Jungle) && _people.Planet.RegionMoisture[region] > 0.45);
            draft.Face(facing + turn);
            if (!RuinLayouts.Lay(kind.Plan, draft)) return null;
            if (!draft.Dry(draft.Gate.X, draft.Gate.Y)) continue;
            draft.Clearing(RuinLayouts.OpenWithin(kind.Plan, draft.Extent));
            pieces = draft.Finish(culture);
            break;
        }
        if (draft == null || pieces is not { Count: > 0 } || !Country.Free(best.At, draft.Extent)) return null;

        RuinSetting setting = SettingOf(coarse, Warmth(region, coarse.Height), _people.Planet.RegionMoisture[region]);
        var (name, note) = RuinNames.Of(kind.Plan, setting, seed, (int)culture, coarse.Sea > 0, best.At, _towns);
        return new RuinSite(key, kind.Style, kind.Plan, setting, name, note, best.At, best.Height, draft.Facing, draft.Extent,
                            draft.World(draft.Gate.X, draft.Gate.Y), culture, seed, pieces, draft.Tracks(0.7), draft.Earthworks, draft.Grounds);
    }

    private static RuinSetting SettingOf(in Lie l, double t, double m)
    {
        if (l.Island) return RuinSetting.Islet;
        if (l.Sea > 0) return l.Height > 15 ? RuinSetting.SeaCliff : RuinSetting.Shore;
        if (l.Lake < 450) return RuinSetting.LakeShore;
        if (l.Pass) return RuinSetting.Pass;
        if (l.Prominence > 0.05) return RuinSetting.Hilltop;
        if (l.Prominence > 0.02 && l.Slope > 0.06) return RuinSetting.Spur;
        if (l.Prominence < -0.03) return l.Slope > 0.06 ? RuinSetting.ValleyHead : RuinSetting.Valley;
        return m < 0.24 && t > 0.4 ? RuinSetting.Desert : m > 0.6 && t > 0.2 ? RuinSetting.Forest : t < 0.36 ? RuinSetting.Moor : RuinSetting.Plain;
    }
}

/// <summary>What people call them, and what they say of them.</summary>
internal static class RuinNames
{
    // The builders' own tongues are dead, and only the names are left.
    private static readonly (string[] Stems, string[] Ends) Sand =
        (["Neb", "Kha", "Set", "Men", "Tet", "Hor", "Sen", "Am", "Pta", "Usir", "Nef", "Djed", "Kem", "Ankh", "Wadj"], ["kare", "hotet", "amet", "mosu", "eru", "senu", "atis", "ofre", "utep", "ankhu"]);
    private static readonly (string[] Stems, string[] Ends) Leaf =
        (["Tak", "Cal", "Ong", "Xul", "Bor", "Yax", "Cop", "Uxa", "Chi", "Sam", "Pra", "Koh", "Itz", "Quir", "Ban"], ["akmel", "enqa", "otun", "obur", "ichal", "actan", "arup", "umah", "awen", "ital"]);
    private static readonly (string[] Stems, string[] Ends) Marble =
        (["Ther", "Cal", "Pell", "Sel", "Dor", "Myr", "Eph", "Lyk", "Kor", "Ar", "Nik", "Her", "Perg"], ["essa", "ion", "ica", "anthe", "opolis", "ene", "inth", "aia", "ora", "eia", "ymos"]);

    public static (string Name, string Note) Of(RuinPlan plan, RuinSetting setting, int seed, int tongue, bool coast, Vec3 at, SphereIndex<Settlement> towns)
    {
        string Old((string[] Stems, string[] Ends) from)
            => from.Stems[(int)(Geo.Hash(seed, 1, 771) * from.Stems.Length)] + from.Ends[(int)(Geo.Hash(seed, 2, 771) * from.Ends.Length)];
        string proper = plan < RuinPlan.JungleCity ? Old(Sand) : plan < RuinPlan.GreatCastle ? Old(Leaf) : plan is >= RuinPlan.AntiqueCity and < RuinPlan.Henge ? Old(Marble)
            : new PlaceNames(seed).Settlement(tongue, coast, setting is RuinSetting.LakeShore, setting is RuinSetting.Hilltop or RuinSetting.Spur or RuinSetting.Pass or RuinSetting.Moor);
        var (pattern, what) = plan switch
        {
            RuinPlan.TempleCity => ("The Temples of {0}", "a temple city half under the sand"),
            RuinPlan.PyramidField => ("The Pyramids of {0}", "tombs of forgotten kings"),
            RuinPlan.DesertTemple => ("The Temple of {0}", "a roofless temple"),
            RuinPlan.SteppedTomb => ("The Steps of {0}", "a stepped tomb"),
            RuinPlan.RockTombs => ("The Tombs of {0}", "tombs cut into the rock"),
            RuinPlan.Colossi => ("The Colossi of {0}", "stone kings with worn faces"),
            RuinPlan.LoneObelisk => ("The Needle of {0}", "a broken obelisk"),
            RuinPlan.LoneSphinx => ("The Sphinx of {0}", "a sphinx nobody remembers the riddle of"),
            RuinPlan.JungleCity => ("The Lost City of {0}", "galleries and a great pyramid under the trees"),
            RuinPlan.JungleTemple => ("The Temple of {0}", "a temple tower in the grip of roots"),
            RuinPlan.JunglePyramid => ("The Pyramid of {0}", "a pyramid with trees on its steps"),
            RuinPlan.StoneHeads => ("The Heads of {0}", "great stone heads, all looking one way"),
            RuinPlan.Stelae => ("The Stones of {0}", "carved stones"),
            RuinPlan.LostGate => ("The Gate of {0}", "a gate that leads nowhere now"),
            RuinPlan.GreatCastle => ("{0} Castle", "a great castle, burnt and left"),
            RuinPlan.Castle => ("{0} Castle", "a ruined castle"),
            RuinPlan.Tower => ("{0} Tower", "a broken watchtower"),
            RuinPlan.Abbey => ("{0} Abbey", "a roofless abbey"),
            RuinPlan.Chapel => ("{0} Chapel", "a chapel without a parish"),
            RuinPlan.AntiqueCity => ("Old {0}", "a city of the ancients"),
            RuinPlan.HillTemple => ("The Temple of {0}", "a temple of the ancients"),
            RuinPlan.Theatre => ("The Theatre of {0}", "a theatre with grass on its seats"),
            RuinPlan.Aqueduct => ("The Arches of {0}", "what stands of an aqueduct"),
            RuinPlan.Columns => ("The Columns of {0}", "a row of columns"),
            RuinPlan.Henge => ("{0} Henge", "a ring of stones, its avenue and its dead"),
            RuinPlan.StoneRing => ("{0} Ring", "a circle of standing stones"),
            RuinPlan.Barrows => ("{0} Barrows", "burial mounds"),
            RuinPlan.Dolmens => ("{0} Dolmen", "a grave of great slabs"),
            RuinPlan.ShipSetting => ("{0} Ships", "graves in the shape of ships"),
            _ => ("{0} Stone", "a stone with runes")
        };
        string where = setting switch
        {
            RuinSetting.Hilltop => "on a hilltop",
            RuinSetting.Spur => "on a spur of the hills",
            RuinSetting.Pass => "in a pass",
            RuinSetting.Valley => "in a hollow of the land",
            RuinSetting.ValleyHead => "at the head of a valley",
            RuinSetting.LakeShore => "by a lake",
            RuinSetting.Shore => "by the sea",
            RuinSetting.SeaCliff => "high above the sea",
            RuinSetting.Islet => "on an islet",
            RuinSetting.Forest => "deep in the forest",
            RuinSetting.Moor => "on the moor",
            RuinSetting.Desert => "out in the desert",
            _ => "in open country"
        };
        var town = towns.Near(at, 150_000).OrderBy(t => t.Meters).FirstOrDefault();
        string far = town.Item == null ? "far from anyone" : $"{town.Meters / 1000:0} km from {town.Item.Name}";
        return (string.Format(pattern, proper), $"{what} {where}, {far}");
    }
}
