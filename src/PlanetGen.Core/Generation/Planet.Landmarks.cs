using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;

namespace PlanetGen.Core.Generation;

public sealed partial class Planet
{
    /// <summary>
    /// Volcanoes and islands. The mesh knows nothing of them: at 65 km a cell, the smallest island
    /// it can hold is the size of Mallorca, and there would be few of those.
    /// </summary>
    public Landmark[] Landmarks { get; private set; } = Array.Empty<Landmark>();

    private void PlaceLandmarks()
    {
        var rng = new Rng(Options.Seed * 6113 + 71);
        var marks = new List<Landmark>();
        var volcanoes = new SphereIndex<double>(200_000);
        int[] fromCoast = HopsFromLand(9);
        SphereIndex<int> water = RiverPoints();

        PlaceArcs(rng, marks, volcanoes, water);
        PlaceHotspots(rng, marks, volcanoes, water);
        PlaceIslands(rng, marks, fromCoast);
        Landmarks = marks.ToArray();
    }

    // ---------------------------------------------------------------- volcanoes

    /// <summary>
    /// Where a sea floor dives under another plate it melts, and the melt comes up in a line behind
    /// the edge: a chain of cones along a continent's rim, or a string of islands in the sea. Where
    /// plates part, lava wells up more quietly.
    /// </summary>
    private void PlaceArcs(Rng rng, List<Landmark> marks, SphereIndex<double> volcanoes, SphereIndex<int> water)
    {
        for (int r = 0; r < Mesh.RegionCount; r++)
        {
            if (!RegionIsPlateBoundary[r]) continue;
            bool oceanic = PlateIsOceanic[RegionPlate[r]], otherOceanic = false;
            foreach (int nb in Mesh.NeighborsOf(r))
                if (RegionPlate[nb] != RegionPlate[r]) otherOceanic |= PlateIsOceanic[RegionPlate[nb]];

            if (RegionCompression[r] > Options.CollisionThreshold)
            {
                if (!oceanic && otherOceanic)
                {
                    int inland = WalkWithin(r, 1 + rng.NextInt(3), rng);
                    if (RegionElevation[inland] is > 0.01 and < 0.38) RaiseOnLand(inland, 95_000, rng, marks, volcanoes, water);
                }
                else if (oceanic && otherOceanic && rng.NextDouble() < 0.8)
                {
                    RaiseAtSea(WalkWithin(r, rng.NextInt(2), rng), 48_000, 1, rng, marks, volcanoes);
                }
            }
            else if (RegionCompression[r] < -Options.CollisionThreshold * 0.5 && rng.NextDouble() < 0.05)
            {
                if (RegionElevation[r] > 0.01) RaiseOnLand(r, 240_000, rng, marks, volcanoes, water, shield: true);
                else if (rng.NextDouble() < 0.25) RaiseAtSea(r, 300_000, 1.6, rng, marks, volcanoes);
            }
        }
    }

    /// <summary>
    /// Plumes that stay put while a plate drifts over them. The youngest island stands on the plume
    /// and still burns; the others trail away downstream, each older, lower and greener, and in
    /// warm water the last are atolls.
    /// </summary>
    private void PlaceHotspots(Rng rng, List<Landmark> marks, SphereIndex<double> volcanoes, SphereIndex<int> water)
    {
        for (int i = 0; i < 14; i++)
        {
            int r = rng.NextInt(Mesh.RegionCount);
            Vec3 at = Mesh.RegionXyz[r];
            Vec3 drift = PlateVelocity(r).TangentTo(at);
            if (drift.Length < 1e-9) continue;
            if (RegionElevation[r] > 0.01)
            {
                RaiseOnLand(r, 200_000, rng, marks, volcanoes, water, shield: true);
                continue;
            }
            double size = rng.Range(0.7, 1.25);
            int count = 4 + rng.NextInt(6);
            for (int k = 0; k < count; k++)
            {
                double age = k / (double)count;
                int region = NearestRegion(at, r);
                r = region;
                if (RegionElevation[region] < -0.01)
                {
                    double radius = size * (1 - 0.75 * age) * rng.Range(9_000, 34_000);
                    if (age > 0.6 && RegionTemperature[region] > 0.55)
                        marks.Add(new Landmark(LandmarkKind.Atoll, at, radius * 0.45, 9, true, 0, 0, rng.NextDouble()));
                    else
                    {
                        marks.Add(new Landmark(LandmarkKind.Shield, at, radius, radius * rng.Range(0.075, 0.12) * (1 - 0.6 * age), true,
                                               radius * rng.Range(0.05, 0.09), k == 0 ? 1 : Math.Max(0, 0.5 - age), rng.NextDouble()));
                        Swarm(marks[^1], rng, marks, (int)(5 * (1 - age)));
                    }
                    volcanoes.Add(at, radius);
                }
                at = Geo.Offset(at, Heading(at, drift) + rng.Range(-0.35, 0.35), rng.Range(55_000, 130_000));
            }
        }
    }

    private void RaiseOnLand(int region, double apart, Rng rng, List<Landmark> marks, SphereIndex<double> volcanoes,
                             SphereIndex<int> water, bool shield = false)
    {
        // Lava fills valleys, so a volcano grown on a river would have pushed the river aside.
        Vec3 best = default;
        double clearest = 0;
        for (int i = 0; i < 14; i++)
        {
            Vec3 p = Geo.Offset(Mesh.RegionXyz[region], rng.Range(0, 2 * Math.PI), 30_000 * Math.Sqrt(rng.NextDouble()));
            double clear = water.Near(p, 40_000).Select(w => w.Meters).DefaultIfEmpty(40_000).Min();
            if (clear <= clearest) continue;
            clearest = clear;
            best = p;
        }
        double radius = shield ? rng.Range(13_000, 26_000) : rng.Range(7_500, 16_000);
        radius = Math.Min(radius, clearest * 0.95);
        if (radius < 5_500 || volcanoes.Near(best, apart).Any()) return;
        volcanoes.Add(best, radius);
        // One in three still smokes; the rest have grown grass or snow over their scars.
        double activity = rng.NextDouble() < 0.34 ? rng.Range(0.45, 1.0) : rng.Range(0, 0.4);
        marks.Add(shield
            ? new Landmark(LandmarkKind.Shield, best, radius, radius * rng.Range(0.06, 0.09), false, radius * rng.Range(0.05, 0.10), activity, rng.NextDouble())
            : new Landmark(LandmarkKind.Volcano, best, radius, radius * rng.Range(0.29, 0.42), false, radius * rng.Range(0.025, 0.055), activity, rng.NextDouble()));
        Swarm(marks[^1], rng, marks, 3 + rng.NextInt(8));
    }

    private void RaiseAtSea(int region, double apart, double size, Rng rng, List<Landmark> marks, SphereIndex<double> volcanoes)
    {
        if (RegionElevation[region] > -0.01) return;
        Vec3 at = Geo.Offset(Mesh.RegionXyz[region], rng.Range(0, 2 * Math.PI), 22_000 * Math.Sqrt(rng.NextDouble()));
        if (volcanoes.Near(at, apart).Any()) return;
        double radius = size * rng.Range(2_800, 13_000);
        volcanoes.Add(at, radius);
        double activity = rng.NextDouble() < 0.4 ? rng.Range(0.45, 1.0) : rng.Range(0, 0.4);
        marks.Add(new Landmark(LandmarkKind.Volcano, at, radius, radius * rng.Range(0.16, 0.27), true, radius * rng.Range(0.04, 0.10), activity, rng.NextDouble()));
        if (radius > 6000) Swarm(marks[^1], rng, marks, 1 + rng.NextInt(4));
    }

    /// <summary>Cinder cones on and about a volcano's flanks.</summary>
    private static void Swarm(Landmark parent, Rng rng, List<Landmark> marks, int count)
    {
        for (int i = 0; i < count; i++)
        {
            double out_ = parent.Radius * rng.Range(0.35, parent.AtSea ? 0.8 : 1.35), radius = rng.Range(230, 720);
            marks.Add(new Landmark(LandmarkKind.CinderCone, Geo.Offset(parent.Center, rng.Range(0, 2 * Math.PI), out_), radius,
                                   radius * rng.Range(0.30, 0.42), false, radius * rng.Range(0.24, 0.36),
                                   parent.Activity * rng.Range(0.3, 1), rng.NextDouble()));
        }
    }

    // ---------------------------------------------------------------- islands

    /// <summary>
    /// Islands gather. A noise decides which seas are strewn with them and which are empty, most
    /// stand on the shelf within sight of a coast, and every one of any size has a litter of smaller
    /// ones about it, down to rocks a boat could be wrecked on.
    /// </summary>
    private void PlaceIslands(Rng rng, List<Landmark> marks, int[] fromCoast)
    {
        var cluster = new SimplexNoise3D(Options.Seed * 389 + 5);
        for (int r = 0; r < Mesh.RegionCount; r++)
        {
            if (RegionElevation[r] >= 0 || RegionTemperature[r] < 0.10) continue;
            Vec3 home = Mesh.RegionXyz[r];
            int hops = fromCoast[r];
            double gathered = Geo.Smooth(-0.05, 0.6, cluster.Fbm(home, 3, 5.0));
            double chance = hops <= 2 ? 0.10 + 0.55 * gathered : hops <= 5 ? 0.03 + 0.30 * gathered : 0.003 + 0.05 * gathered;
            if (rng.NextDouble() >= chance) continue;

            Vec3 at = Geo.Offset(home, rng.Range(0, 2 * Math.PI), 30_000 * Math.Sqrt(rng.NextDouble()));
            // Many small, few large.
            double radius = 900 * Math.Pow(75, Math.Pow(rng.NextDouble(), 2.2));
            if (hops > 5 && RegionTemperature[r] > 0.6 && rng.NextDouble() < 0.4)
            {
                marks.Add(new Landmark(LandmarkKind.Atoll, at, rng.Range(1500, 9000), rng.Range(5, 11), true, 0, 0, rng.NextDouble()));
                continue;
            }
            AddIsland(marks, at, radius, rng);
            int litter = rng.NextInt(4) + (int)(5 * gathered * rng.NextDouble());
            for (int i = 0; i < litter; i++)
            {
                double small = Math.Max(140, radius * 0.45 * Math.Pow(rng.NextDouble(), 1.6));
                Vec3 beside = Geo.Offset(at, rng.Range(0, 2 * Math.PI), (radius + small) * rng.Range(1.15, 2.4));
                AddIsland(marks, beside, small, rng);
                if (small > 500 && rng.NextDouble() < 0.5) Skerries(marks, beside, small, rng);
            }
            Skerries(marks, at, radius, rng);
        }
    }

    private static void Skerries(List<Landmark> marks, Vec3 island, double radius, Rng rng)
    {
        int count = rng.NextInt(6);
        double bearing = rng.Range(0, 2 * Math.PI);     // they lie off one shore, not all round
        for (int i = 0; i < count; i++)
            AddIsland(marks, Geo.Offset(island, bearing + rng.Range(-0.6, 0.6), radius * rng.Range(1.02, 1.3) + rng.Range(80, 900)),
                      rng.Range(22, 130), rng);
    }

    private static void AddIsland(List<Landmark> marks, Vec3 at, double radius, Rng rng)
    {
        // Some lie barely out of the water, some stand up like a wall.
        double steep = Math.Pow(rng.NextDouble(), 1.7);
        double height = 4 + radius * (0.012 + 0.16 * steep) / (1 + radius / 14_000);
        marks.Add(new Landmark(LandmarkKind.Island, at, radius, height, true, 0, 0, rng.NextDouble()));
    }

    // ---------------------------------------------------------------- lookups

    private int[] HopsFromLand(int farthest)
    {
        var hops = new int[Mesh.RegionCount];
        Array.Fill(hops, farthest + 1);
        var queue = new Queue<int>();
        for (int r = 0; r < hops.Length; r++)
            if (RegionElevation[r] >= 0) { hops[r] = 0; queue.Enqueue(r); }
        while (queue.TryDequeue(out int r))
        {
            if (hops[r] >= farthest) continue;
            foreach (int nb in Mesh.NeighborsOf(r))
                if (hops[nb] > hops[r] + 1) { hops[nb] = hops[r] + 1; queue.Enqueue(nb); }
        }
        return hops;
    }

    private SphereIndex<int> RiverPoints()
    {
        var points = new SphereIndex<int>(40_000);
        for (int s = 0; s < Mesh.SideCount; s++)
        {
            if (SideFlow[s] < 0.2 || !TriangleIsRiver[s / 3] || Mesh.SideOppositeSide(s) < 0) continue;
            Vec3 a = Mesh.TriangleXyz[s / 3], b = Mesh.TriangleXyz[Mesh.SideOuterTriangle(s)];
            for (int i = 0; i < 8; i++) points.Add(Vec3.Lerp(a, b, i / 8.0).Normalized(), s);
        }
        return points;
    }

    /// <summary>A region some steps away, all on the same plate.</summary>
    private int WalkWithin(int r, int steps, Rng rng)
    {
        int start = r;
        for (int i = 0; i < steps; i++)
        {
            int next = r;
            double farthest = 0;
            foreach (int nb in Mesh.NeighborsOf(r))
            {
                if (RegionPlate[nb] != RegionPlate[start]) continue;
                double d = (Mesh.RegionXyz[nb] - Mesh.RegionXyz[start]).Length * rng.Range(0.7, 1.3)
                         * (RegionIsPlateBoundary[nb] ? 0.4 : 1);
                if (d > farthest) { farthest = d; next = nb; }
            }
            r = next;
        }
        return r;
    }

    private int NearestRegion(Vec3 p, int from)
    {
        for (; ; )
        {
            int best = from;
            foreach (int nb in Mesh.NeighborsOf(from))
                if (Mesh.RegionXyz[nb].Dot(p) > Mesh.RegionXyz[best].Dot(p)) best = nb;
            if (best == from) return from;
            from = best;
        }
    }

    private static double Heading(Vec3 p, Vec3 direction)
    {
        Vec3.TangentFrame(p, out Vec3 east, out Vec3 north);
        return Math.Atan2(direction.Dot(east), direction.Dot(north));
    }
}
