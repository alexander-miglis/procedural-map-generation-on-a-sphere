using PlanetGen.Core.Civilization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Rendering.Caves;

/// <summary>
/// Lays a cave out into a hill: a mouth where the slope gives it a roof, then a passage that turns out
/// of sight of it and opens into a hall, with rock enough overhead all the way.
/// </summary>
public static class CavePlanner
{
    /// <summary>Rock that has to be left between the passage and the open air, metres.</summary>
    public const double Roof = 3.4;

    private const int Attempts = 14;

    /// <summary>Whether a place is the foot of a rise high and steep enough to walk into.</summary>
    /// <param name="arm">Metres to either side the slope is measured over.</param>
    public static bool Face(Func<double, double, double> ground, double e, double n, double arm, bool sea, out double score, out double heading)
    {
        double gx = ground(e + arm, n) - ground(e - arm, n), gy = ground(e, n + arm) - ground(e, n - arm), g = Math.Sqrt(gx * gx + gy * gy);
        score = 0;
        heading = Math.Atan2(gx, gy);
        if (g < arm * 0.9) return false;
        double ux = gx / g, uy = gy / g, h = ground(e, n);
        double rise = ground(e + ux * 10, n + uy * 10) - h, crest = ground(e + ux * 32, n + uy * 32) - h, front = ground(e - ux * 8, n - uy * 8) - h;
        if (sea ? rise < 6 || crest < 13 || front > -1.5 || h > 3 : rise < 6.5 || crest < 12 || front > 0.4) return false;
        // The foot of a slope before its middle: a way in is found where the ground can still be walked.
        score = Math.Min(rise, 16) + 0.25 * Math.Min(crest, 40) - (sea ? 0 : 0.7 * Math.Max(0, -front - 2.5));
        return true;
    }

    /// <param name="tile">The natural ground around the place, as it is drawn.</param>
    /// <param name="ground">The same with everything dug into it that a cave of this kind can live with.</param>
    /// <param name="kept">Whether nothing else has been dug or built at a point.</param>
    public static Cave? Lay(long id, CaveKind kind, GroundTile tile, IGround ground, Func<Vec3, bool> kept, int seed)
    {
        double Drawn(double e, double n) => ground.At(tile.ToWorld(e, n), 1).HeightMeters;
        var rng = new Rng(seed);
        bool sea = kind == CaveKind.SeaCave, open = kind is CaveKind.Sinkhole or CaveKind.LavaTube;
        double me = 0, mn = 0, heading;
        if (!open || Face(Drawn, 0, 0, 6, false, out _, out _))
        {
            // The wide view found the slope to within a few metres. Find its foot.
            double best = double.MinValue;
            heading = 0;
            for (double e = -18; e <= 18; e += 1.5)
                for (double n = -18; n <= 18; n += 1.5)
                    if (Face(Drawn, e, n, 6, sea, out double score, out double way) && score > best)
                        (best, me, mn, heading) = (score, e, n, way);
            if (best == double.MinValue) return null;
        }
        else
        {
            double gx = tile.At(16, 0) - tile.At(-16, 0), gy = tile.At(0, 16) - tile.At(0, -16);
            // Uphill, or where it is level any way at all.
            heading = Math.Sqrt(gx * gx + gy * gy) > 3 ? Math.Atan2(gx, gy) + rng.Range(-0.3, 0.3) : rng.Range(-Math.PI, Math.PI);
        }

        Vec3 mouth = tile.ToWorld(me, mn);
        double natural = ground.At(mouth, 1).HeightMeters;
        double level = sea ? -rng.Range(1.5, 2.6) : natural;
        var site = new Cave(id, kind, mouth, level, heading, 0, 0, 0) { Plan = null! };
        var (right, _, into) = site.Axes();
        double Top(double x, double z) => ground.At((mouth + (right * x + into * z) / Geo.Radius).Normalized(), 1).HeightMeters - level;

        // Roads, fields and houses stand where the ground has been cut for them. Leave those places be.
        foreach (var (x, z) in new[] { (0.0, -8.0), (0, 0), (-6, 0), (6, 0), (0, 8) })
            if (!kept(site.ToWorld(x, z))) return null;

        for (int attempt = 0; attempt < Attempts; attempt++)
            if (Draw(kind, rng, Top, level, tile.Reach - 28, attempt) is { } plan)
                return site with { Width = plan.Half * 2, Height = plan.Height, Length = plan.Length, Plan = plan };
        return null;
    }

    private static CavePlan? Draw(CaveKind kind, Rng rng, Func<double, double, double> top, double level, double reach, int attempt)
    {
        bool sea = kind == CaveKind.SeaCave, hollow = kind == CaveKind.Sinkhole;
        // ---- the mouth ----
        double rise = top(0, 10) - top(0, 0), wall = top(0, 32) - top(0, 0);
        double meek = 1 - 0.035 * attempt;                       // ask for less each time it does not fit
        double height = meek * kind switch
        {
            CaveKind.SeaCave => rng.Range(7, Math.Clamp(wall * 0.5, 9, 20)),
            CaveKind.LavaTube => rng.Range(5.5, 9.5),
            CaveKind.Sinkhole => rng.Range(4.6, 7),
            CaveKind.Limestone => rng.Range(5, Math.Clamp(rise * 0.9, 6.5, 14)),
            CaveKind.Gorge => rng.Range(4.5, Math.Clamp(rise * 0.9, 6, 12)),
            _ => rng.Range(4.2, Math.Clamp(rise * 0.8, 5.5, 10.5))
        };
        double half = Math.Max(1.7, height * kind switch
        {
            CaveKind.LavaTube => rng.Range(0.62, 0.85),
            CaveKind.Sinkhole => rng.Range(0.6, 0.85),
            CaveKind.Limestone => rng.Range(0.48, 0.85),
            CaveKind.SeaCave => rng.Range(0.38, 0.72),
            _ => rng.Range(0.36, 0.64)
        });

        // The gentler the slope, the steeper the way has to go down before it has a roof.
        double slope = Math.Clamp(rise / 10, -0.2, 3);
        double bowl = hollow ? rng.Range(9, 14) : 0, bowlDepth = hollow ? bowl * rng.Range(0.42, 0.55) : 0;
        double slant = sea ? 0 : hollow ? rng.Range(0.42, 0.55) : Math.Clamp((height + 1.2) / 12 - slope, 0.03, 0.6);
        double Line(double z) => -slant * Math.Max(0, z);

        double from = 0;
        for (; from > -16; from -= 0.5)
        {
            double highest = Math.Max(top(0, from), Math.Max(top(-half * 0.8, from), top(half * 0.8, from)));
            if (from <= -1 && highest > 1.3 && !hollow) return null;             // a bank in front of the way in
            if (highest < (sea ? -0.2 : 0.25)) break;
        }
        if (from <= -16) return null;
        from -= sea ? 2.5 : 1.0;

        // Where the hill is over the way in for good. A cliff can be all notches, so it is felt out from
        // the inside, and closely.
        double Lowest(double z)
        {
            double lowest = double.MaxValue;
            for (double x = -half - 1; x <= half + 1; x += 0.75) lowest = Math.Min(lowest, top(x, z));
            return lowest;
        }
        double to = hollow ? 34 : 21;
        if (Lowest(to) < Line(to) + height + 1.2) return null;
        for (; to > (hollow ? bowl * 2 : 1); to -= 0.5)
            if (Lowest(to - 0.5) < Line(to - 0.5) + height + 1.2) break;
        if (to > (hollow ? 31 : 18)) return null;
        // Where the drawn ground is all teeth, nothing can be fitted to it.
        for (double z0 = from; z0 < to && !sea; z0 += 1)
            for (double x0 = -half - 3; x0 <= half + 3; x0 += 1)
                if (Math.Abs(top(x0 - 1, z0) + top(x0 + 1, z0) - 2 * top(x0, z0)) > 2.2) return null;
        double straight = to + 2.5;
        to += 1.5;

        // ---- the way in ----
        double length = kind switch
        {
            CaveKind.LavaTube => rng.Range(85, 150),
            CaveKind.Limestone => rng.Range(75, 140),
            CaveKind.Sinkhole => rng.Range(75, 125),
            CaveKind.SeaCave => rng.Range(48, 95),
            CaveKind.Gorge => rng.Range(55, 105),
            _ => rng.Range(50, 100)
        };
        double phase = rng.Range(0, 1000), grade = sea ? rng.Range(0.025, 0.05) : -rng.Range(0.02, 0.10);
        double turn = (rng.NextDouble() < 0.5 ? -1 : 1) * rng.Range(0.95, 1.45), tight = half + rng.Range(7, 11);
        double second = rng.Range(-1.0, 1.0), between = rng.Range(8, 22);
        bool lava = kind == CaveKind.LavaTube;
        if (lava) (turn, tight) = (turn * 0.8, tight + 12);

        var way = new List<Station>();
        double x = 0, z = from - 1, floor = 0, psi = 0, along = z, lowestCover = double.MaxValue;
        double turned = 0, turnedAgain = 0;
        for (; along <= length; along += 1)
        {
            double into = Geo.Smooth(straight, straight + 7, along), end = 1 - 0.45 * Geo.Smooth(length - 9, length, along);
            double h = height * Mix(1, (lava ? 1.0 : 0.95) + (lava ? 0.12 : 0.42) * Wave(phase, along / 8), into) * end;
            double w = half * Mix(1, (lava ? 1.05 : 1.0) + (lava ? 0.18 : 0.50) * Wave(phase + 70, along / 7), into) * end;
            (h, w) = (Math.Max(h, 2.3), Math.Max(w, 1.35));
            double roof = double.MaxValue;
            for (int k = -3; k <= 3; k++)
            {
                double off = k * (w + 1.2) / 3, px = x + Math.Cos(psi) * off, pz = z - Math.Sin(psi) * off;
                roof = Math.Min(roof, top(px, pz) - (floor + h));
            }
            if (along > to)
            {
                double needed = Mix(1.4, Roof, Geo.Smooth(to, to + 6, along));
                // Not enough hill. Go down for it if there is room to, or end here if this is far enough in.
                if (roof < needed)
                {
                    if (way[^1].Along < 44) return null;
                    break;
                }
                lowestCover = Math.Min(lowestCover, along > to + 6 ? roof : double.MaxValue);
            }
            way.Add(new Station(x, z, floor, w, h, along));

            if (along >= straight && Math.Abs(turned) < Math.Abs(turn)) { double d = Math.Sign(turn) / tight; turned += d; psi += d; }
            else if (along > straight + Math.Abs(turn) * tight + between && Math.Abs(turnedAgain) < Math.Abs(second))
            {
                double d = Math.Sign(second) / tight;
                turnedAgain += d;
                psi += d;
            }
            if (along > straight) psi += (lava ? 0.012 : 0.03) * Wave(phase + 30, along / 9);
            x += Math.Sin(psi);
            z += Math.Cos(psi);
            if (Math.Max(Math.Abs(x), Math.Abs(z)) > reach) return null;
            // Down the slant until there is a good roof, then gently.
            double steep = along < 0 ? 0 : along < straight ? slant : slant * (1 - Geo.Smooth(2.5, 6, roof)) * (1 - Geo.Smooth(straight + 10, straight + 24, along));
            floor -= steep;
            if (along > straight) floor += (sea ? grade : Math.Max(grade, -0.12)) * (1 - Math.Min(1, steep / 0.2)) + 0.03 * Wave(phase + 11, along / 6);
        }
        if (way[^1].Along < 42 || lowestCover < Roof * 0.99) return null;
        if (!sea && way.Min(s => s.Floor) + level < 2) return null;             // it would have drowned

        // ---- halls ----
        var halls = new List<Hall>();
        void Open(double part, double least, double most, double tall)
        {
            Station s = way[Math.Clamp((int)(part * way.Count), 0, way.Count - 1)];
            if (s.Along < straight + 14) return;
            double rx = rng.Range(least, most), rz = rx * rng.Range(0.75, 1.3), h = rx * tall * rng.Range(0.8, 1.15), drop = sea ? 0 : rng.Range(0.1, 0.6);
            for (int shrink = 0; shrink < 9; shrink++, rx *= 0.9, rz *= 0.9, h *= 0.9)
            {
                bool fits = true;
                for (int k = 0; k < 17 && fits; k++)
                {
                    double r = k == 0 ? 0 : k < 9 ? 0.6 : 1, a = k * Math.PI / 4;
                    double roof = top(s.X + Math.Cos(a) * r * (rx + 1), s.Z + Math.Sin(a) * r * (rz + 1)) - (s.Floor - drop + h * Math.Sqrt(1 - r * r * 0.96));
                    fits = roof > Roof;
                }
                if (!fits) continue;
                if (rx < 4.2 || h < 4.0) return;
                halls.Add(new Hall(s.X, s.Z, s.Floor - drop, rx, rz, h));
                return;
            }
        }
        switch (kind)
        {
            case CaveKind.LavaTube: Open(0.62, 6, 9, 0.8); break;
            case CaveKind.SeaCave: Open(0.93, 7, 12, 0.9); break;
            case CaveKind.Limestone or CaveKind.Sinkhole: Open(0.93, 8, 15, 0.85); Open(0.58, 6, 10, 0.95); break;
            default: Open(0.92, 6, 11, 0.85); if (rng.NextDouble() < 0.4) Open(0.6, 5, 7, 1.0); break;
        }
        if (halls.Count == 0) return null;

        // ---- water ----
        var pools = new List<Pool>();
        if (sea) pools.Add(new Pool(0, 0, 0, -level));            // the sea itself, as far in as it reaches
        else if (!lava && rng.NextDouble() < (kind is CaveKind.Limestone or CaveKind.Sinkhole ? 0.85 : 0.45))
        {
            Hall h = halls[0];
            double r = Math.Min(h.RadiusX, h.RadiusZ) * rng.Range(0.45, 0.68), a = rng.Range(0, 2 * Math.PI), off = (Math.Min(h.RadiusX, h.RadiusZ) - r) * 0.8;
            pools.Add(new Pool(h.X + Math.Cos(a) * off, h.Z + Math.Sin(a) * off, r, h.Floor - 0.12));
        }

        double collarAt = hollow ? bowl : to * 0.42;
        double collar = hollow ? bowl + 8 : Math.Clamp(Math.Max(half * 2.6, height * 1.7) + 6, 13, 30);
        return new CavePlan
        {
            Kind = kind, Seed = (int)(rng.NextUInt64() & 0x7FFFFFFF),
            Way = way.ToArray(), Halls = halls.ToArray(), Pools = pools.ToArray(),
            Half = half, Height = height, Slant = slant, CutFrom = from, CutTo = to,
            BowlAt = bowl, BowlRadius = bowl, BowlDepth = bowlDepth,
            Collar = collar, CollarAt = collarAt, Cover = lowestCover,
            Ground = new GroundPatch(collar + collarAt + 6, 0.5, top)
        };
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    /// <summary>A smooth wander between -1 and 1.</summary>
    private static double Wave(double phase, double t)
    {
        double i = Math.Floor(t), f = t - i;
        double a = Geo.Hash((long)i, (long)(phase * 1000), 77) * 2 - 1, b = Geo.Hash((long)i + 1, (long)(phase * 1000), 77) * 2 - 1;
        return a + (b - a) * f * f * (3 - 2 * f);
    }
}
