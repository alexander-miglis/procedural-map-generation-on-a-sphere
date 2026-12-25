using System.Diagnostics;
using System.Globalization;
using PlanetGen.Cli;
using PlanetGen.Core.Generation;
using PlanetGen.Rendering;

var planetOptions = new PlanetOptions();
// Slider-mode sun: a headless export's lighting must be a function of nothing but its arguments,
// not of a clock. --render-sun-from-clock true opts back in.
var renderOptions = new RenderOptions { SunFromClock = false };

string output = "planet.png";
int width = 1400, height = 1400;
int spinFrames = 0;
bool quiet = false;
string? savePreset = null;

var binder = new OptionBinder();
binder.Add(planetOptions, "Planet");
binder.Add(renderOptions, "Render");
binder.Add(renderOptions.Civilization, "Civilization");

// A preset has to be applied before the other switches so explicit flags still win.
for (int i = 0; i < args.Length; i++)
{
    string? presetPath = null;
    if (args[i] is "--preset" or "-p" && i + 1 < args.Length) presetPath = args[i + 1];
    else if (args[i].StartsWith("--preset=")) presetPath = args[i]["--preset=".Length..];

    if (presetPath != null)
    {
        try
        {
            var preset = Preset.Load(presetPath);
            planetOptions = preset.Planet;
            renderOptions = preset.Render;
            binder = new OptionBinder();
            binder.Add(planetOptions, "Planet");
            binder.Add(renderOptions, "Render");
            binder.Add(renderOptions.Civilization, "Civilization");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error: could not load preset: {ex.Message}");
            return 2;
        }
    }
}

for (int i = 0; i < args.Length; i++)
{
    string arg = args[i];

    if (arg is "--help" or "-h" or "-?")
    {
        PrintHelp(binder);
        return 0;
    }

    string name;
    if (arg.StartsWith("--")) name = arg[2..];
    else if (arg.Length > 1 && arg[0] == '-' && !char.IsDigit(arg[1]) && arg[1] != '.') name = arg[1..];
    else
    {
        Console.Error.WriteLine($"error: unexpected argument '{arg}'");
        return 2;
    }

    string? inlineValue = null;
    int eq = name.IndexOf('=');
    if (eq >= 0)
    {
        inlineValue = name[(eq + 1)..];
        name = name[..eq];
    }

    string? Next()
    {
        if (inlineValue != null) return inlineValue;
        if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) return args[++i];
        return null;
    }

    switch (name)
    {
        case "out" or "o": output = Next() ?? output; continue;
        case "width" or "w": width = ParseInt(Next()); continue;
        case "height": height = ParseInt(Next()); continue;
        case "size": width = height = ParseInt(Next()); continue;
        case "spin": spinFrames = ParseInt(Next()); continue;
        case "quiet" or "q": quiet = true; continue;
        case "preset" or "p": Next(); continue; // already handled above
        case "save-preset": savePreset = Next(); continue;
    }

    if (!binder.Knows(name))
    {
        Console.Error.WriteLine($"error: unknown option '--{name}'. Try --help.");
        return 2;
    }

    // Bare booleans may appear with no value at all; TrySet reads a missing value as true.
    if (!binder.TrySet(name, Next(), out string error))
    {
        Console.Error.WriteLine($"error: {error}");
        return 2;
    }
}

width = Math.Clamp(width, 64, 16384);
height = Math.Clamp(height, 64, 16384);

if (savePreset != null)
{
    Preset.Save(savePreset, planetOptions, renderOptions);
    if (!quiet) Console.WriteLine($"Saved preset to {savePreset}");
}

var stopwatch = Stopwatch.StartNew();
var planet = Planet.Generate(planetOptions, quiet ? null : m => Console.WriteLine($"  {m}"));

if (!quiet)
{
    Console.WriteLine();
    Console.WriteLine($"  seed          {planetOptions.Seed}");
    Console.WriteLine($"  regions       {planet.RegionCount:N0}");
    Console.WriteLine($"  triangles     {planet.Mesh.TriangleCount:N0}");
    Console.WriteLine($"  plates        {planet.PlateRootRegion.Length} " +
                      $"({planet.PlateIsOceanic.Count(o => o)} oceanic)");
    Console.WriteLine($"  land          {planet.LandFraction:P1}");
    Console.WriteLine($"  elevation     {planet.MinElevation:0.00} .. {planet.MaxElevation:0.00}");
    Console.WriteLine($"  river reaches {planet.Rivers(renderOptions.RiverThreshold).Count():N0} from {planet.RiverSources.Length:N0} sources");
    Console.WriteLine($"  lakes         {planet.Lakes.Length:N0}");
    Console.WriteLine($"  generated in  {planet.GenerationTime.TotalMilliseconds:0} ms");
    if (renderOptions.ShowSettlements || renderOptions.ShowRoads || renderOptions.ShowSeaLanes || renderOptions.ShowRealms)
    {
        var people = Inhabitants.For(planet, renderOptions);
        Console.WriteLine($"  realms        {people.Realms.Count:N0}");
        Console.WriteLine($"  settlements   {people.Settlements.Count:N0} " +
                          $"({people.Settlements.Count(s => s.Rank != PlanetGen.Core.Civilization.SettlementRank.Town):N0} cities, " +
                          $"{people.Settlements.Count(s => s.IsPort):N0} ports)");
        Console.WriteLine($"  roads         {people.Roads.Count:N0}, {people.Roads.Sum(r => r.LengthKm):N0} km");
        Console.WriteLine($"  sea lanes     {people.SeaLanes.Count:N0}");
        Console.WriteLine($"  settled in    {people.StageTimings.Sum(t => t.Elapsed.TotalMilliseconds):0} ms " +
                          $"({string.Join(", ", people.StageTimings.Select(t => $"{t.Stage} {t.Elapsed.TotalMilliseconds:0}"))})");
    }
    Console.WriteLine();
}

if (spinFrames > 1)
{
    string directory = Path.GetDirectoryName(Path.GetFullPath(output)) ?? ".";
    string stem = Path.GetFileNameWithoutExtension(output);
    string extension = Path.GetExtension(output);
    Directory.CreateDirectory(directory);

    double startLongitude = renderOptions.CameraLongitude;
    for (int frame = 0; frame < spinFrames; frame++)
    {
        renderOptions.CameraLongitude = startLongitude + 360.0 * frame / spinFrames;
        string path = Path.Combine(directory, $"{stem}{frame:D4}{extension}");
        PlanetRenderer.SavePng(planet, renderOptions, width, height, path);
        if (!quiet) Console.WriteLine($"  frame {frame + 1}/{spinFrames} -> {path}");
    }
    renderOptions.CameraLongitude = startLongitude;
}
else
{
    string full = Path.GetFullPath(output);
    Directory.CreateDirectory(Path.GetDirectoryName(full) ?? ".");
    PlanetRenderer.SavePng(planet, renderOptions, width, height, full);
    if (!quiet) Console.WriteLine($"Wrote {full} ({width}x{height}) in {stopwatch.ElapsedMilliseconds} ms total");
}

return 0;

static int ParseInt(string? s)
    => s != null && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
        ? v
        : throw new ArgumentException($"expected an integer, got '{s}'");

static void PrintHelp(OptionBinder binder)
{
    Console.WriteLine("""
        planetgen -- procedural map generation on a sphere

        Generates a planet with tectonic plates, elevation, rainfall, rivers and biomes,
        then renders it as a PNG. Following the approach described at
        https://www.redblobgames.com/x/1843-planet-generation/

        Usage:
          planetgen [options]

        Output:
          --out, -o <file>             output PNG path                        [planet.png]
          --width, -w <px>             image width                            [1400]
          --height <px>                image height                           [1400]
          --size <px>                  set both width and height
          --spin <n>                   write n frames of a full rotation
          --preset, -p <file>          load settings from a JSON preset
          --save-preset <file>         write the resolved settings to JSON
          --quiet, -q                  suppress progress output
          --help, -h                   show this text

        Booleans accept 'true'/'false' or may be given bare to mean true.
        Colours accept #RRGGBB, #RRGGBBAA or 'none'.
        """);

    foreach (var group in binder.Entries.GroupBy(e => e.Group))
    {
        Console.WriteLine();
        Console.WriteLine($"{group.Key} options:");
        foreach (var entry in group) Console.WriteLine(binder.Describe(entry));
    }

    Console.WriteLine("""

        Examples:
          planetgen --seed 7 --point-count 25000 --sea-level 0.15 -o earthlike.png
          planetgen --projection Mollweide --size 2000 --color-mode Biome --show-legend
          planetgen --projection Equirectangular --width 2048 --height 1024 --show-graticule
          planetgen --color-mode Plates --show-plate-boundaries --show-wind
          planetgen --spin 60 -o frames/globe.png --point-count 12000
        """);
}
