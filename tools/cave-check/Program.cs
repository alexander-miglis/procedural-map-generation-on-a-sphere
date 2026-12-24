using System.Globalization;
using PlanetGen.App;
using PlanetGen.CaveCheck;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Caves;

CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
const double D = Math.PI / 180;
long began = Environment.TickCount64;
string mode = args.Length > 0 ? args[0] : "help";
double Arg(int i) => double.Parse(args[i]);

if (mode == "parity")
{
    // The height the processor works out beside the one that was drawn, at a few places.
    using var stage = new Stage(12345, 640, 360);
    stage.Options.ShowWorkedLand = false;
    stage.Options.ShowProps = false;
    var query = new SurfaceQuery(stage.Planet, stage.Options);
    double f = Stage.DetailFrequency(stage.Planet, stage.Options);
    var places = new (string, double, double)[] { ("cliff1", -5.58685, -124.19213), ("cliff2", -23.89163, -130.74835), ("alps", -13.2, -28.8), ("mesa", 41.2, 77.5),
        ("volcano", 32.83888, -31.70713), ("rolling", -55.8, 67.5), ("cliff3", -16.71629, 169.19269) };
    foreach (var (name, lat, lon) in places)
        foreach (int level in new[] { 0, 1, 2, 3 })
        {
            stage.Stand(lat, lon, 0, -10, 2);
            stage.Frames(2);
            var (metres, where) = stage.Level(level);
            double cap = Math.Log2(0.5 / (HeightPyramid.SpacingOf(level) * f)), fine = Math.Log2(0.5 / (HeightPyramid.SpacingOf(0) * f));
            var errors = new List<double>(); var coarser = new List<double>(); var slopes = new List<double>();
            for (int y = 8; y < 512; y += 33)
                for (int x = 8; x < 512; x += 33)
                {
                    Vec3 p = where(x, y);
                    double z = query.ElevationAt(p, cap) * 22500, z0 = query.ElevationAt(p, fine) * 22500;
                    errors.Add(Math.Abs(z - metres[y * 512 + x]));
                    coarser.Add(Math.Abs(z0 - metres[y * 512 + x]));
                    slopes.Add(Math.Abs(metres[y * 512 + x] - metres[y * 512 + x + 4]) / (4 * 0.5 * Math.Pow(2, level)));
                }
            errors.Sort(); coarser.Sort(); slopes.Sort();
            string Row(List<double> l) => $"med {l[l.Count / 2]:0.000} p95 {l[l.Count * 95 / 100]:0.000} max {l[^1]:0.000}";
            Console.WriteLine($"{name,-8} level {level}: cpu-gpu same cap {Row(errors)} | finest cpu vs this level {Row(coarser)} | slope {Row(slopes)}");
        }
    var clock = System.Diagnostics.Stopwatch.StartNew();
    Vec3 q0 = Vec3.FromLatLon(-13.2 * D, -28.8 * D);
    double sum = 0;
    for (int i = 0; i < 2000; i++) sum += query.ElevationAt(Geo.Offset(q0, i, i), 14);
    Console.WriteLine($"one height inland {clock.Elapsed.TotalMilliseconds / 2000 * 1000:0.0} us");
    clock.Restart();
    q0 = Vec3.FromLatLon(-5.58685 * D, -124.19213 * D);
    for (int i = 0; i < 2000; i++) sum += query.ElevationAt(Geo.Offset(q0, i, i * 0.1), 14);
    Console.WriteLine($"one height at the coast {clock.Elapsed.TotalMilliseconds / 2000 * 1000:0.0} us");
    return;
}
if (mode == "census")
{
    // Random places on land; every spot of the field within a few kilometres of each.
    // census <places> <radius km> <random seed> [out file]
    // Instead of a number of places, a list: lat,lon;lat,lon;...
    var named = args[1].Contains(',') ? args[1].Split(';').Select(p => p.Split(',').Select(double.Parse).ToArray()).ToList() : null;
    int places = named?.Count ?? (int)Arg(1);
    double radius = Arg(2) * 1000;
    var rng = new Rng((int)Arg(3));
    using var stage = new Stage(12345, 320, 180);
    stage.Options.ShowProps = false;
    stage.Stand(40, 18, 0, -10, 3000);
    stage.Frames(3);
    CaveScene caves = stage.Renderer.Caves!;
    Console.WriteLine($"stage up after {Environment.TickCount64 - began} ms");
    for (int i = 0; caves.Field == null; i++) { stage.Frames(1); if (i == 20) throw new InvalidOperationException($"no field: {caves.Error}"); }
    Console.WriteLine($"field open after {Environment.TickCount64 - began} ms");
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var found = new List<Cave>();
    int spots = 0, promising = 0;
    var asked = new List<(Vec3 At, long Key)>();
    for (int i = 0; i < places; i++)
    {
        double z = rng.Range(-1, 1), a = rng.Range(-Math.PI, Math.PI);
        var at = new Vec3(Math.Sqrt(1 - z * z) * Math.Cos(a), Math.Sqrt(1 - z * z) * Math.Sin(a), z);
        if (named != null) at = Vec3.FromLatLon(named[i][0] * D, named[i][1] * D);
        asked.AddRange(caves.Field!.Spots(at, radius));
    }
    Console.WriteLine($"{asked.Count} spots after {clock.Elapsed.TotalSeconds:0.0} s");
    asked = asked.DistinctBy(s => s.Key).ToList();
    spots = asked.Count;
    var look = asked.AsParallel().Where(s => caves.Field!.Promising(s.At)).ToList();
    promising = look.Count;
    double cheap = clock.Elapsed.TotalSeconds;
    Task<Cave?>[] all = look.Select(s => caves.Settle(caves.Field!, s.At, s.Key)).ToArray();
    Console.WriteLine($"{spots} spots, {promising} promising ({cheap:0.0} s)");
    double told = 0;
    while (!Task.WaitAll(all, 1))
    {
        stage.Frames(1);
        if (clock.Elapsed.TotalSeconds > told + 5) Console.WriteLine($"  {told = clock.Elapsed.TotalSeconds:0.0} s: {all.Count(t => t.IsCompleted)} done, tiles {caves.Tiles} waiting {caves.Waiting} pool {ThreadPool.ThreadCount} threads {ThreadPool.PendingWorkItemCount} pending");
    }
    found.AddRange(all.Where(t => t.Result != null).Select(t => t.Result!));
    double total = 4 * Math.PI * Geo.Radius * Geo.Radius / (CaveField.Spacing * CaveField.Spacing);
    Console.WriteLine($"{spots} spots, {promising} promising ({cheap:0.0} s), {found.Count} caves, {clock.Elapsed.TotalSeconds:0.0} s in all, error {caves.Error}");
    foreach (var g in found.GroupBy(c => c.Kind).OrderBy(g => g.Key))
        Console.WriteLine($"  {g.Key,-10} {g.Count(),5}  on the planet about {g.Count() * total / spots:0,0}   width {g.Average(c => c.Width):0.0} height {g.Average(c => c.Height):0.0} length {g.Average(c => c.Length):0}");
    if (args.Length > 4)
        File.WriteAllLines(args[4], found.Select(c => $"{c.Kind} {c.LatitudeDegrees:0.000000} {c.LongitudeDegrees:0.000000} {c.HeadingDegrees:0.0} {c.Width:0.0} {c.Height:0.0} {c.Length:0} {c.Level:0.0} {c.Id}"));
    return;
}
if (mode == "test")
{
    // test <list from census> <first,step[,count]> [walks]: whether caves sit in the ground that is really
    // drawn around them. The renderer is taken there and its own heights are read back.
    string[] lines = File.ReadAllLines(args[1]);
    int[] pick = args[2].Split(',').Select(int.Parse).ToArray();
    int walks = args.Length > 3 ? (int)Arg(3) : 0;
    using var stage = new Stage(12345, 320, 180);
    stage.Options.ShowProps = false;
    var tally = new SortedDictionary<string, (int Passed, int Of, List<double> Values)>();
    void Note(CaveKind kind, string what, bool passed, double value)
    {
        foreach (string row in new[] { what + " | all", what + " | " + kind })
        {
            var t = tally.GetValueOrDefault(row, (0, 0, new List<double>()));
            t.Item3.Add(value);
            tally[row] = (t.Item1 + (passed ? 1 : 0), t.Item2 + 1, t.Item3);
        }
    }
    var walked = new Dictionary<CaveKind, int>();
    int done = 0;
    for (int line = pick[0]; line < lines.Length && done < (pick.Length > 2 ? pick[2] : 1000); line += pick[1])
    {
        string[] f = lines[line].Split(' ');
        Vec3 mouth = Vec3.FromLatLon(double.Parse(f[1]) * D, double.Parse(f[2]) * D);
        stage.Stand(double.Parse(f[1]), double.Parse(f[2]), 0, -10, 40);
        stage.Frames(3);
        CaveScene caves = stage.Renderer.Caves!;
        if (caves.Known.FirstOrDefault(c => c.Id == long.Parse(f[8])) is not { } cave) { Console.WriteLine($"{line}: no such cave ({caves.Error})"); continue; }
        done++;
        CavePlan plan = cave.Plan;
        Station middle = plan.Way[plan.Way.Length / 2];
        Vec3 over = cave.ToWorld(middle.X, middle.Z);
        stage.Stand(over.Latitude / D, over.Longitude / D, 0, -10, 40);
        stage.Frames(2);
        // The two finest levels, turned about so that a point can be looked up.
        Vec3 camera = Vec3.FromLatLon(stage.Options.CameraLatitude * D, stage.Options.CameraLongitude * D);
        var levels = new List<Func<Vec3, double?>>();
        for (int level = 0; level < 2; level++)
        {
            var (metres, where) = stage.Level(level);
            Vec3 a = where(0, 0), b = where(511, 0), c = where(0, 511);
            Vec3 across = b - a, up = c - a;
            levels.Add(p =>
            {
                double u = (p - a).Dot(across) / across.Dot(across) * 511, v = (p - a).Dot(up) / up.Dot(up) * 511;
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                if (i < 1 || j < 1 || i > 509 || j > 509) return null;
                (u, v) = (u - i, v - j);
                return (metres[j * 512 + i] * (1 - u) + metres[j * 512 + i + 1] * u) * (1 - v) + (metres[(j + 1) * 512 + i] * (1 - u) + metres[(j + 1) * 512 + i + 1] * u) * v;
            });
        }
        double Drawn(double x, double z) { Vec3 p = cave.ToWorld(x, z); return (levels[0](p) ?? levels[1](p) ?? double.NaN) - cave.Level; }

        bool sea = cave.Kind == CaveKind.SeaCave, hollow = cave.Kind == CaveKind.Sinkhole;
        var report = new List<string>();
        if (!sea)
        {
            double off = Drawn(0, 0);
            Note(cave.Kind, "1 threshold within 0.3 m of the drawn ground", Math.Abs(off) < 0.3, Math.Abs(off));
            report.Add($"threshold {off:0.00}");
        }
        else
        {
            // The sea has to reach the way in, and the floor of the mouth has to be under it.
            double front = double.MinValue;
            for (double x = -plan.Half * 0.6; x <= plan.Half * 0.6; x += 1) front = Math.Max(front, Drawn(x, plan.CutFrom) + cave.Level);
            double floor = plan.Way.First(s => s.Along >= 0).Floor + cave.Level;
            Note(cave.Kind, "5 sea in front of the mouth is at least 0.3 m deep", front < -0.3, -front);
            Note(cave.Kind, "6 floor of the mouth is 1 to 3 m under the sea", floor is < -1 and > -3, -floor);
            Note(cave.Kind, "7 water in the cave stands at the level of the sea", Math.Abs(plan.Pools[0].Level + cave.Level) < 0.01, Math.Abs(plan.Pools[0].Level + cave.Level));
            report.Add($"front {front:0.0} floor {floor:0.0} dry from {plan.Way.FirstOrDefault(s => s.Floor + cave.Level > 0).Along:0}");
        }
        double cover = double.MaxValue, coverAt = 0, lip = double.MaxValue, worst = 0;
        foreach (Station s in plan.Way)
        {
            int at = Array.IndexOf(plan.Way, s);
            Station next = plan.Way[Math.Min(at + 1, plan.Way.Length - 1)], last = plan.Way[Math.Max(at - 1, 0)];
            double psi = Math.Atan2(next.X - last.X, next.Z - last.Z);
            for (int k = -4; k <= 4; k++)
            {
                double aside = k / 4.0 * s.Half, x = s.X + Math.Cos(psi) * aside, z = s.Z - Math.Sin(psi) * aside;
                double rock = Drawn(x, z) - (s.Floor + s.Height * Math.Sqrt(Math.Max(0, 1 - k * k / 16.0)));
                if (double.IsNaN(rock)) continue;
                if (s.Along > plan.CutTo + 2) { if (rock < cover) (cover, coverAt) = (rock, s.Along); }
                else if (s.Along > plan.CutTo - 1 && s.Along < plan.CutTo + 1) lip = Math.Min(lip, rock);
            }
        }
        foreach (Hall h in plan.Halls)
            for (int k = 0; k < 24; k++)
            {
                double r = k < 8 ? 0.35 : k < 16 ? 0.7 : 1, a = k * Math.PI / 4, rock = Drawn(h.X + Math.Cos(a) * r * h.RadiusX, h.Z + Math.Sin(a) * r * h.RadiusZ) - (h.Floor + h.Height * Math.Sqrt(1 - r * r));
                if (rock < cover) (cover, coverAt) = (rock, -k);
            }
        for (double x = -plan.Half; x <= plan.Half; x += 0.4)
        {
            double tall = plan.Height * Math.Sqrt(Math.Max(0, 1 - x * x / (plan.Half * plan.Half))) - plan.Slant * plan.CutTo;
            for (double z = plan.CutTo - 0.2; z < plan.CutTo + 6; z += 0.4) lip = Math.Min(lip, Drawn(x, z) - tall);
        }
        Note(cave.Kind, "2 at least 2 m of rock over every step past the cut and over the halls", cover >= 2, cover);
        Note(cave.Kind, "3 drawn hill closes over the mouth where the cut ends", lip > 0, lip);
        for (double z = -plan.Collar * 0.5; z < plan.Collar; z += 0.7)
            for (double x = -plan.Collar * 0.7; x < plan.Collar * 0.7; x += 0.7) worst = Math.Max(worst, Math.Abs(Drawn(x, z) - plan.Ground.At(x, z)));
        Note(cave.Kind, "4 ground the rock was fitted to within 0.5 m of the drawn", worst < 0.5, worst);
        report.Add($"cover {cover:0.0} at {coverAt:0}, lip {lip:0.0}, fit {worst:0.00}");

        if (walked.GetValueOrDefault(cave.Kind) < walks)
        {
            walked[cave.Kind] = walked.GetValueOrDefault(cave.Kind) + 1;
            // In by the mouth on foot, to the end, out again, then over the top of the hill.
            var path = new List<Station>();
            for (double z = plan.CutFrom - 6; z < plan.CutFrom; z += 0.7) path.Add(new Station(0, z, double.NaN, 0, 0, z));
            path.AddRange(plan.Way.Where(s => s.Along > plan.CutFrom && s.Along < plan.Length - 3));
            int inside = 0, of = 0, wrong = 0, lost = 0;
            void Step(double x, double z, double eye = 2)
            {
                Vec3 p = cave.ToWorld(x, z);
                stage.Options.CameraLatitude = p.Latitude / D;
                stage.Options.CameraLongitude = p.Longitude / D;
                stage.Options.EyeHeightMeters = eye;
                stage.Frames(1);
            }
            Step(0, plan.CutFrom - 6); Step(0, plan.CutFrom - 6); Step(0, plan.CutFrom - 6);
            foreach (Station s in path.Concat(Enumerable.Reverse(path)))
            {
                Step(s.X, s.Z);
                if (s.Along < plan.CutTo + 1) continue;
                of++;
                if (caves.Inside == null) { lost++; continue; }
                double up = caves.EyeLevel - cave.Level - s.Floor;
                bool pool = plan.Pools.Any(q => q.Radius > 0 && Math.Pow(s.X - q.X, 2) + Math.Pow(s.Z - q.Z, 2) < q.Radius * q.Radius * 1.5) || sea;
                if (up > 0.2 && up < s.Height + 8 && (up < 4 || pool || plan.Halls.Length > 0)) inside++; else { wrong++; report.Add($"at {s.Along:0} eye {up:0.0} over the floor, roof at {s.Height:0.0}"); }
            }
            bool out_ = caves.Inside == null;
            int fell = 0, above = 0;
            Step(0, plan.CutFrom - 6, 60);
            foreach (Station s in plan.Way.Where(s => s.Along > plan.CutTo + 6))
            {
                if (above == 0) foreach (double eye in new[] { 60.0, 60, 30, 8 }) Step(s.X, s.Z, eye);
                Step(s.X, s.Z);
                above++;
                if (caves.Inside != null) fell++;
            }
            Note(cave.Kind, "8 walk: in the cave at every step past the cut, there and back", lost == 0 && wrong == 0, lost + wrong);
            Note(cave.Kind, "9 walk: out in the open again afterwards, and never through the hill from above", out_ && fell == 0, fell);
            report.Add($"walk {inside}/{of} lost {lost} wrong {wrong}, out {out_}, fell {fell}/{above}");
        }
        Console.WriteLine($"{line} {cave.Kind} {cave.LatitudeDegrees:0.0000} {cave.LongitudeDegrees:0.0000}: {string.Join("; ", report)}");
    }
    Console.WriteLine($"{done} caves, {(Environment.TickCount64 - began) / 1000} s, error {stage.Renderer.Caves!.Error}");
    foreach (var (name, t) in tally)
    {
        t.Values.Sort();
        Console.WriteLine($"{t.Passed,4}/{t.Of,-4} {100.0 * t.Passed / t.Of,5:0}%  {name}   (least {t.Values[0]:0.00}, median {t.Values[t.Values.Count / 2]:0.00}, most {t.Values[^1]:0.00})");
    }
    return;
}
if (mode == "cost")
{
    // cost <list from census> <line,line,...> [width]: whole frames with caves switched on and off by turns.
    string[] lines = File.ReadAllLines(args[1]);
    int width = args.Length > 3 ? (int)Arg(3) : 1920;
    using var stage = new Stage(12345, width, width * 9 / 16);
    stage.Options.SunAltitude = 35;
    // Others use the card too, and that only ever adds: the quicker frames are the truer ones.
    static double Middle(IEnumerable<double> v) { var l = v.Order().ToList(); return l[l.Count / 5]; }
    void Compare(string name)
    {
        var on = new List<(double Gpu, double Cpu)>(); var off = new List<(double Gpu, double Cpu)>();
        string passes = "";
        RenderOptions o = stage.Options;
        var stand = (o.CameraLatitude, o.CameraLongitude, o.HeadingDegrees, o.PitchDegrees, o.EyeHeightMeters);
        for (int turn = 0; turn < 12; turn++)
        {
            o.ShowCaves = turn % 2 == 0;
            (o.CameraLatitude, o.CameraLongitude, o.HeadingDegrees, o.PitchDegrees, o.EyeHeightMeters) = stand;
            stage.Frames(4);
            stage.Clocked = o.ShowCaves ? on : off;
            stage.Renderer.ResetTiming();
            stage.Frames(12);
            stage.Clocked = null;
            if (o.ShowCaves) passes = string.Join(", ", stage.Renderer.GroundTiming.Split("gpu ms: ")[1].Split(", ").Where(p => p.StartsWith("cave") || p.StartsWith("terr")));
        }
        o.ShowCaves = true;
        Console.WriteLine($"  {name,-34} gpu {Middle(on.Select(f => f.Gpu)):0.00} ms with, {Middle(off.Select(f => f.Gpu)):0.00} without; cpu {Middle(on.Select(f => f.Cpu)):0.00} with, {Middle(off.Select(f => f.Cpu)):0.00} without; {passes}");
    }
    foreach (int line in args[2].Split(',').Select(int.Parse))
    {
        string[] f = lines[line].Split(' ');
        stage.Stand(double.Parse(f[1]), double.Parse(f[2]), 0, -10, 40);
        stage.Frames(4);
        CaveScene caves = stage.Renderer.Caves!;
        if (caves.Known.FirstOrDefault(c => c.Id == long.Parse(f[8])) is not { } cave) { Console.WriteLine($"{line}: no such cave ({caves.Error})"); continue; }
        Console.WriteLine($"{line} {cave.Kind}, {width} x {width * 9 / 16}");
        void At(double x, double z, double eye, double pitch) { Vec3 p = cave.ToWorld(x, z); stage.Stand(p.Latitude / D, p.Longitude / D, cave.HeadingDegrees, pitch, eye); stage.Frames(3); }
        At(20, -200, 12, 0); Compare("200 m off");
        At(0, -20, 2, 5); Compare("20 m off");
        At(0, cave.Plan.CutFrom + 1.5, 2, 0); Compare("in the mouth");
        // Inside there is nothing to compare with: without the cave the camera is on the hill.
        Station s = cave.Plan.Way[cave.Plan.Way.Length / 2];
        At(s.X, s.Z, -1.8, 0);
        stage.Clocked = new();
        stage.Frames(24);
        Console.WriteLine($"  {"inside",-34} gpu {Middle(stage.Clocked.Select(c => c.Gpu)):0.00} ms, cpu {Middle(stage.Clocked.Select(c => c.Cpu)):0.00}; {stage.Renderer.GroundTiming.Split("gpu ms: ")[1]}");
        stage.Clocked = null;
    }
    foreach (var (name, lat, lon) in new[] { ("plain, no cave within reach", -55.8, 67.5), ("open sea", 0.0, -160.0) })
    {
        stage.Stand(lat, lon, 10, -6, 30);
        stage.Frames(6);
        CaveScene caves = stage.Renderer.Caves!;
        Vec3 here = Vec3.FromLatLon(lat * D, lon * D);
        double nearest = caves.Known.Select(c => Geo.Meters(c.Mouth, here)).DefaultIfEmpty(double.PositiveInfinity).Min();
        Console.WriteLine($"{name}: nearest known cave {nearest / 1000:0.0} km");
        Compare(name);
    }
    // Flying over new country, where spots keep having to be looked at; nothing is waited for.
    stage.Renderer.WaitForGround = false;
    foreach (bool show in new[] { true, false, true, false })
    {
        stage.Options.ShowCaves = show;
        stage.Stand(41.2, 77.2, 90, -8, 150);
        stage.Frames(10);
        stage.Clocked = new();
        int tiles = stage.Renderer.Caves!.Tiles;
        for (int i = 0; i < 420; i++)
        {
            stage.Options.CameraLongitude += 5.0 / 111195 / Math.Cos(41.2 * D);
            double paused = GC.GetTotalPauseDuration().TotalMilliseconds;
            int uploads = stage.Renderer.Caves!.Uploads;
            stage.Frames(1);
            paused = GC.GetTotalPauseDuration().TotalMilliseconds - paused;
            if (stage.Clocked[^1].Cpu > 30) Console.WriteLine($"    frame {i}: {stage.Clocked[^1].Cpu:0} ms, collecting garbage {paused:0} ms, {stage.Renderer.Caves!.Uploads - uploads} caves handed to the card");
        }
        var gpu = stage.Clocked.Select(c => c.Gpu).Order().ToList(); var cpu = stage.Clocked.Select(c => c.Cpu).Order().ToList();
        Console.WriteLine($"flight at 300 m/s, caves {show}: gpu median {gpu[210]:0.00} p95 {gpu[399]:0.00} most {gpu[^1]:0.00}; cpu median {cpu[210]:0.00} p95 {cpu[399]:0.00} most {cpu[^1]:0.00}; {stage.Renderer.Caves!.Tiles - tiles} squares of ground looked at");
        stage.Clocked = null;
    }
    return;
}
if (mode == "tour")
{
    // tour <out folder> <list from census> <line,line,...> [views] [sun altitude] [width]: a set of pictures of each. A P among the views leaves out the plants.
    string folder = args[1];
    Directory.CreateDirectory(folder);
    string[] lines = File.ReadAllLines(args[2]);
    string views = args.Length > 4 ? args[4] : "abcdefgh";
    int width = args.Length > 6 ? (int)Arg(6) : 960;
    using var stage = new Stage(12345, width, width * 9 / 16);
    stage.Options.ShowProps = !views.Contains('P');
    foreach (int line in args[3].Split(',').Select(int.Parse))
    {
        string[] f = lines[line].Split(' ');
        double lat = double.Parse(f[1]), lon = double.Parse(f[2]);
        Vec3 mouth = Vec3.FromLatLon(lat * D, lon * D);
        stage.Stand(lat, lon, 0, -10, 40);
        stage.Frames(4);
        CaveScene caves = stage.Renderer.Caves!;
        if (caves.Known.FirstOrDefault(c => c.Id == long.Parse(f[8])) is not { } cave) { Console.WriteLine($"{line}: no such cave ({caves.Error})"); continue; }
        CavePlan plan = cave.Plan;
        stage.Options.SunAzimuth = cave.HeadingDegrees + 180 + 35;
        stage.Options.SunAltitude = args.Length > 5 ? Arg(5) : 35;
        Console.WriteLine($"{line}: {string.Join(' ', f)}; way {plan.Way.Length} halls {plan.Halls.Length} pools {plan.Pools.Length} slant {plan.Slant:0.00} cut {plan.CutFrom:0.0}..{plan.CutTo:0.0} cover {plan.Cover:0.0}");

        void Shoot(string name, double x, double z, double turn, double? pitch, double eye, (double X, double Y, double Z)? look = null)
        {
            Vec3 at = cave.ToWorld(x, z);
            stage.Stand(at.Latitude / D, at.Longitude / D, cave.HeadingDegrees + turn, pitch ?? 0, eye);
            stage.Frames(3);
            if (look is { } t)
            {
                double level = eye < 0 && !double.IsNaN(caves.EyeLevel) ? caves.EyeLevel : stage.Renderer.GroundMetersAboveSea + Math.Max(eye, 2);
                double dx = t.X - x, dz = t.Z - z;
                stage.Options.HeadingDegrees = cave.HeadingDegrees + Math.Atan2(dx, dz) / D;
                stage.Options.PitchDegrees = Math.Atan2(cave.Level + t.Y - level, Math.Sqrt(dx * dx + dz * dz)) / D;
            }
            stage.Frames(1);
            stage.Renderer.ResetTiming();
            stage.Frames(3);
            stage.Shot(Path.Combine(folder, $"{line:00}{name}.png"));
            RenderOptions o = stage.Options;
            if (views.Contains('D'))
            {
                var (metres, where) = stage.Level(0);
                for (double z0 = -8; z0 < 20; z0 += 1)
                {
                    var row = new List<string>();
                    for (int j = 0; j < 512; j++) for (int i = 0; i < 512; i++)
                    {
                        if (Math.Abs(i - 256) > 90 || Math.Abs(j - 256) > 90) continue;
                        var (px, pz) = cave.ToPlan(where(i, j));
                        if (pz >= z0 && pz < z0 + 0.5 && Math.Abs(px) < plan.Half) row.Add($"{metres[j * 512 + i]:0}/{plan.Ground.At(px, pz) + cave.Level:0}");
                    }
                    Console.WriteLine($"    z {z0}: {string.Join(' ', row)}");
                }
            }
            Console.WriteLine($"  {name} {o.CameraLatitude:0.000000} {o.CameraLongitude:0.000000} {o.HeadingDegrees:0.0} {o.PitchDegrees:0.0} {o.EyeHeightMeters:0.0} in {caves.Inside != null} {caves.Triangles / 1000} k | {stage.Renderer.GroundTiming.Split("gpu ms: ")[1]}");
        }
        Station Way(double along) => plan.Way.MinBy(s => Math.Abs(s.Along - along));
        (double, double, double) Eye(Station s, double up = 1.6) => (s.X, s.Floor + up, s.Z);
        var middle = (0.0, plan.Height * 0.4, 1.0);
        Hall hall = plan.Halls[0];
        if (views.Contains('a')) Shoot("a", 20, -200, 0, null, 12, middle);
        if (views.Contains('b')) Shoot("b", 4, -20, 0, null, 2, middle);
        if (views.Contains('c')) Shoot("c", 0, plan.CutFrom + 1.5, 0, null, 2, Eye(Way(plan.CutTo + 6)));
        Station d = Way(plan.CutTo + 9), e = Way(plan.CutTo + 24);
        if (views.Contains('d')) Shoot("d", d.X, d.Z, 0, null, -1.8, Eye(Way(e.Along - 4)));
        if (views.Contains('e')) { Station s = Way(Math.Max(plan.Length * 0.93 - hall.RadiusZ * 1.1, plan.CutTo + 12)); Shoot("e", s.X, s.Z, 0, null, -1.8, (hall.X, hall.Floor + hall.Height * 0.4, hall.Z)); }
        if (views.Contains('f')) Shoot("f", d.X, d.Z, 0, null, -1.8, (0, 1.6, 0));
        if (views.Contains('g')) Shoot("g", 6, -22, 0, null, 34, middle);
        foreach (var (name, away) in new[] { ('i', 300), ('j', 420), ('k', 450), ('l', 510), ('m', 540), ('n', 800) })
            if (views.Contains(name)) Shoot(name.ToString(), away * 0.1, -away, 0, null, 0.12 * away, middle);
        if (views.Contains('r'))
        {
            // All round the mouth, low and high, near and not so near: whatever is open to the sky or to nothing would show.
            int n = 0;
            foreach (var (away, eye) in new[] { (9.0, 2.0), (17, 9), (24, 30) })
                foreach (double a in new[] { -80, -50, -20, 20, 50, 80 })
                    Shoot($"r{n++:00}", Math.Sin(a * D) * (away + plan.Half), plan.BowlAt - Math.Cos(a * D) * (away + plan.BowlRadius), 0, null, eye, (0, plan.Height * 0.45, plan.BowlAt + 2));
            foreach (var (x, z, eye) in new[] { (0.0, 30.0, 25.0), (12, 25, 18), (-12, 25, 18), (0, 14, 14), (8, 8, 20), (-8, 8, 20) })
                Shoot($"r{n++:00}", x, plan.BowlAt + z, 0, null, eye, (0, 0, plan.BowlAt - 2));
        }
        if (views.Contains('h')) Shoot("h", -14, 46, 0, null, 26, (0, 1, -3));
    }
    return;
}
Console.WriteLine("modes: parity, census, test, cost, tour");
