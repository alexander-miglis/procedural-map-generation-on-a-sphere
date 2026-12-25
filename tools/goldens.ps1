# Renders the canonical verification vantages through the app's GPU probe and (optionally)
# compares them against a stored baseline. Usage:
#   tools/goldens.ps1 -Out goldens/current            # render the set
#   tools/goldens.ps1 -Out goldens/current -Baseline goldens/baseline   # render + compare
# A comparison failure prints the per-image mean absolute difference; small nonzero values are
# expected across driver/GPU changes, structural regressions show up as large ones.
#
# The set is deliberately shaped around how this renderer has actually failed. Five bugs in one
# session were found by the user and none by this script, because every vantage here ran a single
# static frame, at 8,000 regions, within a few hundred metres of the ground -- while the app is
# flown from two metres to orbit at 120,000 regions with a moving camera. So:
#   * everything runs at 120,000 regions, where the atlas is stretched thinnest
#   * `alt-*` is one place at six altitudes, because altitude is where the march used to fall apart
#   * `lod-*` captures the false-colour clipmap view, so LOD structure is checked directly rather
#     than inferred from whatever artifact it happens to produce
#   * `walk-alpine` flies the camera in before capturing and is compared against the *still* render
#     of the same spot, not against a stored image -- a cache that follows the camera is invisible
#     to any single-frame test, and that is exactly the class of bug that shipped
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Baseline,
    [double]$Tolerance = 2.0
)

$repo = Split-Path $PSScriptRoot -Parent
$app = Join-Path $repo 'src\PlanetGen.App\bin\Release\net10.0-windows\PlanetGen.exe'
if (-not (Test-Path $app)) { throw "Build Release first: $app not found" }
New-Item -ItemType Directory -Force $Out | Out-Null

# Regions for every surface vantage. The atlas gives ~6 texels per region here, which is the
# regime the app actually ships in and the one the 8,000-region goldens never exercised.
$P = 120000

# name, surface?, w, h, regions, scale%, seed, lat, lon, heading, pitch, eyeM, quality, probeScale,
# walkDegrees, lodDebug, clockHours.  Trailing values may be omitted; supplying clockHours turns
# the day/night clock on for that vantage.
#
# Land vantages are the ArchetypeClassifier exemplars *at 120,000 regions* -- the classifier picks
# different places than it does at 8,000, and goldens named "alpine" have to actually be alpine.
$vantages = @(
    @('globe-default',   $false, 900, 900, 8000, 100),

    # Ground to orbit from one alpine vantage. Nothing about the terrain is meant to change as the
    # camera climbs -- same cache, same mesh, only which clipmap rings get drawn -- so the ladder is
    # what says so.
    @('alt-ground',  $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40,  -6,      2),
    @('alt-low',     $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40,  -6,   1800),
    @('alt-air',     $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40, -12,  15000),
    @('alt-high',    $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40, -25,  50000),
    @('alt-orbit',   $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40, -45, 400000),
    # Deep space, nadir: the whole planet in frame. This is where the clipmap's coarsest ring and
    # the depth encoding's far range are actually exercised -- the "terrain ends in a circle of
    # sea" bug lived above 400 km, where no golden looked.
    @('alt-space',   $true, 1280, 720, $P, 100, 12345, -13.2, -28.8,  0, -90, 8000000),

    # One exemplar per remaining terrain archetype. These are the regression guard for landscape
    # diversity: if the classifier or the shader's character blending drifts, they stop looking like
    # four different places.
    @('arch-dunes',    $true, 1280, 720, $P, 100, 12345, -16.5,  70.8, 20, -5,  250),
    @('arch-mesa',     $true, 1280, 720, $P, 100, 12345,  41.2,  77.5, 60, -7,  900),
    @('arch-badlands', $true, 1280, 720, $P, 100, 12345,  33.4, 92.94, 30, -9,  500),
    @('arch-rolling',  $true, 1280, 720, $P, 100, 12345, -55.8,  67.5, 10, -6,  700),

    # Water. Every golden used to be land, which is how three separate sea-surface bugs (ring
    # banding, coastal stripes, the near-nadir precision blow-up) reached the user unseen. The
    # shoreline is now the exact intersection of the terrain mesh with the sea sphere, resolved by
    # the depth buffer, so these are also what proves that intersection is clean.
    @('surface-shore',     $true, 1280, 720, $P, 100, 12345, 28.745142, -34.329051, 68, -8, 30),
    @('surface-cliffs',    $true, 1280, 720, $P, 100, 12345, -44.45609, 51.33026, -102, 3, 35),
    @('surface-coast',     $true, 1280, 720, $P, 100, 12345,  -1.6,-152.5, 180, -25,  20000),
    @('surface-sea-level', $true, 1280, 720, $P, 100, 12345,   0.0,  -6.8,  30,  -2,     20),
    @('surface-sea-nadir', $true, 1280, 720, $P, 100, 12345,   0.0,  -6.8,   0, -85,      5),

    # Where the parameterisations are most likely to go wrong: the tangent frame degenerates at the
    # pole, and the cube atlas has a seam along a face edge.
    @('surface-pole',    $true, 1280, 720, $P, 100, 12345, 89.5,  0, 0, 2, 500),
    @('surface-cubeedge',$true, 1280, 720, $P, 100, 12345, 10,   45, 90, 0, 800),

    # False-colour by clipmap level. Distinct hues per ring, blending through the morph bands.
    # This is the only view in which "which level served this pixel" is visible at all.
    @('lod-ground', $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40,  -6,   1800, 2, 1, 0, 1),
    @('lod-orbit',  $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40, -45, 400000, 2, 1, 0, 1),

    # Sea states. The whole ocean -- wave spectrum, whitecaps, breakers, shore wash -- is
    # regenerated from the world seed plus these conditions, so calm and storm are the two ends of
    # the range the weather system will drive between. `sea-surf` looks along a beach, which is the
    # only place breakers, wash foam and wet sand all appear at once.
    @('sea-calm',  $true, 1280, 720, $P, 100, 12345, 0.0, -6.8, 30, -4, 12, 2, 1, 0, 0, 10, 96.1, 180, 0.12, 0,  4.5, 0),
    @('sea-storm', $true, 1280, 720, $P, 100, 12345, 0.0, -6.8, 30, -4, 12, 2, 1, 0, 0, 10, 96.1, 180, 0.12, 0, 21.0, 1),
    @('sea-surf',  $true, 1280, 720, $P, 100, 12345, 28.745142, -34.329051, 68, -12, 5),
    # The swash zone, with the foam field given 25 s to build. Everything persistent about the
    # shoreline -- wash foam, stranded lace, wet sand -- takes several wave cycles to appear, and
    # the timing loop only simulates half a second, so without the settle these read as empty.
    @('sea-swash', $true, 1280, 720, $P, 100, 12345, 28.745142, -34.329051, 68, -25, 12, 2, 1, 0, 0, 10, 96.1, 180, 0.12, 0, 11, 0, 25),

    # Plants and stones. The forest is deterministic from seed and cell, its density comes from
    # Woodland.cs, and every trunk stands on ground the GPU supplied -- so a drift in the sowing,
    # the density or the height pyramid all show up here.
    @('props-forest',  $true, 1280, 720, 8000, 100, 12345,   0.0,  -6.8, 20, -12, 60),
    @('props-savanna', $true, 1280, 720, 8000, 100, 12345, -28.6, -14.46, 10, -6, 12),

    # The day/night clock: the same alpine country under a clock-driven sun. Dusk (facing the low
    # sun, long shadows) and local midnight (near-black, ambient floor only). If the terminator,
    # the sky's night fade or the shadow march decouple from the clock, these two stop looking
    # like evening and night.
    @('clock-dusk',  $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, -90, -4, 1800, 2, 1, 0, 0, 19.3),
    @('clock-night', $true, 1280, 720, $P, 100, 12345, -13.2, -28.8,  40, -6, 1800, 2, 1, 0, 0, 2.0),

    # The ocean 100 km from the pyramid's anchor. Every golden above captures with the anchor
    # sitting on the camera, which is the one configuration in which the ocean's coordinate
    # precision cannot fail -- and it failed everywhere else, breaking the wave lattice and the
    # foam noise into per-pixel dither along every shoreline. This is the vantage that sees it.
    @('sea-far', $true, 1280, 720, $P, 100, 12345, 28.745142, -34.329051, 68, -25, 12, 2, 1, 0.9, 0, 10, 96.1, 180, 0.12, 0, 11, 0, 20),

    # Flown in over ~130 km (far enough to force the pyramid to re-anchor) before capturing.
    # Checked against alt-low below rather than against a stored image.
    @('walk-alpine', $true, 1280, 720, $P, 100, 12345, -13.2, -28.8, 40, -6, 1800, 2, 1, 1.2, 0)
)

Add-Type -AssemblyName System.Drawing
$failures = 0

# Mean absolute channel difference over a sparse grid, ignoring a 10 px border.
function Get-Mad($pathA, $pathB) {
    $a = [System.Drawing.Bitmap]::FromFile($pathA)
    $b = [System.Drawing.Bitmap]::FromFile($pathB)
    try {
        if ($a.Width -ne $b.Width -or $a.Height -ne $b.Height) { return [double]::MaxValue }
        $sum = 0.0; $count = 0
        for ($y = 10; $y -lt $a.Height - 10; $y += 4) {
            for ($x = 10; $x -lt $a.Width - 10; $x += 4) {
                $ca = $a.GetPixel($x, $y); $cb = $b.GetPixel($x, $y)
                $sum += [Math]::Abs($ca.R - $cb.R) + [Math]::Abs($ca.G - $cb.G) + [Math]::Abs($ca.B - $cb.B)
                $count++
            }
        }
        return $sum / (3 * $count)
    }
    finally { $a.Dispose(); $b.Dispose() }
}

# Surface vantages render through the app's GPU probe (raw-GL frame capture), all in one run: the
# rivers, roads and towns of the planet take half a minute, and are worked out once for all of them.
$list = Join-Path (Resolve-Path $Out) 'vantages.lst'
$inv = [Globalization.CultureInfo]::InvariantCulture
$vantages | Where-Object { $_[1] } | ForEach-Object {
    $v = $_
    $old = Join-Path (Resolve-Path $Out) "$($v[0]).png"
    if (Test-Path $old) { Remove-Item $old }
    $words = @((Join-Path (Resolve-Path $Out) "$($v[0]).txt"), 'surface', $old)
    $words += $v[2..($v.Count - 1)] | ForEach-Object { [Convert]::ToString($_, $inv) }
    $words -join '|'
} | Set-Content $list
Start-Process -FilePath $app -ArgumentList '--probe-list', "`"$list`"" -Wait
Remove-Item $list

foreach ($v in $vantages) {
    $name = $v[0]
    $png = Join-Path (Resolve-Path $Out) "$name.png"

    if (-not $v[1]) {
        # Globe vantages render through the CLI (deterministic Skia raster).
        $cli = Join-Path $repo 'src\PlanetGen.Cli\bin\Release\net10.0\planetgen.exe'
        & $cli --seed 12345 --point-count 8000 --size $v[2] --quiet -o $png | Out-Null
    }
    if (-not (Test-Path $png)) { Write-Output "RENDER FAILED $name"; $failures++; continue }

    if ($Baseline) {
        $base = Join-Path $Baseline "$name.png"
        if (-not (Test-Path $base)) { Write-Output "NO BASELINE   $name"; continue }
        $mad = Get-Mad $base $png
        $verdict = if ($mad -le $Tolerance) { 'ok  ' } else { $failures++; 'FAIL' }
        Write-Output ("{0} {1,-18} mad={2:0.000}" -f $verdict, $name, $mad)
    }
    else {
        Write-Output "rendered $name"
    }
}

# Camera-invariance across frames. walk-alpine flew ~130 km into the vantage that alt-low renders
# from a standing start; the two must agree. A drifting cache, a re-anchor that loses its offset,
# or a level that regenerates against the wrong frame all show up here and are invisible to every
# stored-image comparison above.
#
# The threshold is not zero because perfect equality is not on offer: the levels of the flight hang
# on the grid it set out with, and the mesh then samples the same continuous surface at other points
# -- a diffuse ~4.5 mad of resample noise (measured), concentrated on steep ground where snow and
# rock meet. It was ~2 while a level knew nothing finer than its own texels; see HeightPyramid.Finer. The bug this check exists for is different in kind,
# not degree: terrain that traveled with the camera measured ~26 mad, flat across the frame.
$still = Join-Path (Resolve-Path $Out) 'alt-low.png'
$walked = Join-Path (Resolve-Path $Out) 'walk-alpine.png'
if ((Test-Path $still) -and (Test-Path $walked)) {
    $mad = Get-Mad $still $walked
    $verdict = if ($mad -le 6.0) { 'ok  ' } else { $failures++; 'FAIL' }
    Write-Output ("{0} {1,-18} mad={2:0.000}  (flown in vs standing still)" -f $verdict, 'walk-invariance', $mad)
}

if ($Baseline) { Write-Output $(if ($failures -eq 0) { 'ALL GOLDENS PASS' } else { "$failures GOLDEN(S) FAILED" }) }
exit $failures
