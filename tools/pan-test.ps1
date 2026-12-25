# Camera-invariance ("pan rigidity") regression test.
#
# Why this exists separately from goldens.ps1: a golden is a single static frame, so it can only
# catch terrain that renders *wrongly*. It structurally cannot catch terrain that renders correctly
# but *changes shape as the camera moves* -- and that is a whole bug class in an anchored-noise
# renderer, where every octave's lattice coordinate is split into a CPU-computed camera anchor plus
# a shader-side delta. If the anchor's baked frequency and the delta's multiplier ever disagree,
# the field slides under the camera and the landscape wobbles as you walk. That shipped once
# (the Phase 2 domain warp sampled octave 0's anchor at 0.4x its baked frequency) and no static
# test could have seen it.
#
# Method: render the same vantage twice from near-nadir, separated by a small eastward step. Under
# a near-orthographic view that step is very nearly a pure horizontal image translation, so if the
# terrain is camera-invariant there exists a pixel shift that maps one frame onto the other almost
# exactly. Cross-correlate over candidate shifts and look at the *shape* of the residual profile:
#
#   rigid terrain  -> a deep, narrow minimum  (residual collapses at the true shift)
#   swimming terrain -> a flat profile        (no shift maps A onto B, because A and B differ)
#
# The flatness is the real signal, which is why this checks the peak-to-floor ratio and not just
# the residual. Measured on the warp bug: flat at ~25.8 everywhere (ratio 1.24). After the fix:
# 8.7 at the peak against a ~26 flat floor.
#
# Two criteria, both contrast-independent: the peak must land where the geometry predicts, and it
# must be a real minimum against the decorrelated floor (the median residual over all shifts).

param(
    [string]$Out = "$PSScriptRoot\..\goldens\pan",
    [int]$ShiftTolerance = 3,    # px the measured displacement may differ from the predicted one
    [double]$MaxDepth = 0.75     # best/median residual; ~1.0 means a flat profile, i.e. swimming
)

$ErrorActionPreference = 'Stop'
$repo = Resolve-Path "$PSScriptRoot\.."
$app = Join-Path $repo 'src\PlanetGen.App\bin\Release\net10.0-windows\PlanetGen.exe'
if (-not (Test-Path $app)) { throw "build PlanetGen.App in Release first: $app" }
New-Item -ItemType Directory -Force $Out | Out-Null
Add-Type -AssemblyName System.Drawing

# Vantages chosen to exercise the coordinate transforms most at risk, not just scenery:
#   dunes    - anisotropic squash along the camera's east axis
#   mesa     - terracing, and the archetype that first showed the wobble
#   alpine   - highest amplitude, so any sliding is most visible
#
# Eye height matters more than it looks. This test assumes the eastward step produces a near-pure
# image translation, which is only true when the terrain's relief is small compared to the eye
# height -- otherwise ordinary perspective parallax moves near ridges further than far valleys, no
# single shift fits, and the profile goes flat for a perfectly camera-invariant renderer. So each
# vantage is flown high enough that relief << altitude. Alpine needs the most room by far.
# Re-derived at 120,000 regions -- the ArchetypeClassifier picks different exemplars there, and a
# vantage named "dunes" has to actually be dunes.
$vantages = @(
    @('pan-dunes',  -16.5,  70.8,   1200),
    @('pan-mesa',    41.2,  77.5,  30000),
    @('pan-alpine', -13.2, -28.8,  90000),
    # Ground level, looking along the surface. The nadir vantages above all sit high enough that
    # only coarse, stable clipmap levels are in play, which is why they passed while the ground
    # view rippled: near the camera the fine levels dominate and their boundaries are metres away.
    # It hangs over a dune: on a mountainside the near slope moves farther than the far one, and
    # perspective alone fails the test.
    @('pan-ground',  16.77312, 59.97839, 60)
)

# Ground metres per pixel, calibrated against a measured frame (107 m of easting produced a 17 px
# shift at 4000 m eye) rather than derived from the FOV, because the probe's -85 deg pitch is not
# quite nadir and stretches the footprint.
$metresPerPixelPerMetreOfEye = 0.001574
$targetShiftPx = 17

function Get-LonStep($lat, $eye) {
    $metres = $targetShiftPx * $metresPerPixelPerMetreOfEye * $eye
    return $metres / (111320.0 * [Math]::Cos($lat * [Math]::PI / 180.0))
}

function Get-Frame($png, $lat, $lon, $eye) {
    $a = @('--probe-backend', (Join-Path $Out 'rep.txt'), 'surface', $png,
           1280, 720, 120000, 100, 12345, $lat, $lon, 0, -85, $eye)
    Start-Process -FilePath $app -ArgumentList ($a | ForEach-Object { "$_" }) -Wait
}

# Mean absolute difference between A shifted horizontally by $shift and B, over the interior only
# (the margin keeps content that slid in from off-frame out of the comparison).
function Get-Residual($a, $b, $shift, $margin) {
    $sum = 0.0; $count = 0
    for ($y = $margin; $y -lt $a.Height - $margin; $y += 3) {
        for ($x = $margin; $x -lt $a.Width - $margin; $x += 3) {
            $xa = $x + $shift
            if ($xa -lt 0 -or $xa -ge $a.Width) { continue }
            $ca = $a.GetPixel($xa, $y); $cb = $b.GetPixel($x, $y)
            $sum += [Math]::Abs($ca.R - $cb.R) + [Math]::Abs($ca.G - $cb.G) + [Math]::Abs($ca.B - $cb.B)
            $count++
        }
    }
    if ($count -eq 0) { return [double]::MaxValue }
    return $sum / (3 * $count)
}

$failures = 0
foreach ($v in $vantages) {
    $name, $lat, $lon, $eye = $v
    $pngA = Join-Path $Out "$name-a.png"
    $pngB = Join-Path $Out "$name-b.png"
    $step = Get-LonStep $lat $eye
    Get-Frame $pngA $lat $lon $eye
    Get-Frame $pngB $lat ($lon + $step) $eye

    $a = [System.Drawing.Bitmap]::FromFile($pngA)
    $b = [System.Drawing.Bitmap]::FromFile($pngB)
    try {
        $best = [double]::MaxValue; $bestShift = 0; $sadProfile = @()
        foreach ($shift in -40..40) {
            $res = Get-Residual $a $b $shift 60
            $sadProfile += $res
            if ($res -lt $best) { $best = $res; $bestShift = $shift }
        }
    }
    finally { $a.Dispose(); $b.Dispose() }

    # Judge against the decorrelated floor (the median over all candidate shifts), not against the
    # zero-shift residual. Zero shift is only ~17 px away from the truth, so on a low-contrast
    # vantage -- alpine at altitude is near-uniform snow -- it scores almost as well as the true
    # shift and a zero-shift ratio reports "flat" for terrain that is perfectly rigid. The median
    # is what a genuinely mismatched alignment costs, so best/median measures whether a real
    # minimum exists independently of how much contrast the scene happens to have.
    $sorted = $sadProfile | Sort-Object
    $median = $sorted[[int]($sorted.Count / 2)]
    $depth = if ($median -gt 0.0001) { $best / $median } else { 1.0 }

    # The strongest and most contrast-independent check: did the scene move by the amount physics
    # predicts? Swimming terrain has no reason to peak at exactly the predicted displacement.
    $drift = [Math]::Abs($bestShift - $targetShiftPx)

    $ok = ($drift -le $ShiftTolerance) -and ($depth -le $MaxDepth)
    $verdict = if ($ok) { 'ok  ' } else { $failures++; 'FAIL' }
    Write-Output ("{0} {1,-12} shift={2,3}px (want {3})  residual={4,6:0.00}  best/median={5:0.00}" -f `
        $verdict, $name, $bestShift, $targetShiftPx, $best, $depth)
}

if ($failures -gt 0) {
    Write-Output "`n$failures vantage(s) FAILED -- terrain is not camera-invariant."
    Write-Output "A best/median near 1.0 means no pixel shift maps one frame onto the other: the field is"
    Write-Output "sliding under the camera. Check that every anchored-noise sample advances its"
    Write-Output "delta by the SAME frequency its anchor was baked at (see WARP_FREQ)."
    exit 1
}
Write-Output "`nALL PAN CHECKS PASSED"
