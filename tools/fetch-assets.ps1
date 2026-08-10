# Downloads the prepared prop set into assets/plants.
#
# The scans behind these are film geometry -- 289 MB of raw download that tools/prep-plant.py
# decimates into the ~61 MB the app actually loads. Neither size belongs in git, so the processed
# result is published as a release asset and fetched on first build instead.
#
#   tools/fetch-assets.ps1            # fetch if assets/plants is empty
#   tools/fetch-assets.ps1 -Force     # re-fetch over whatever is there
#
# To rebuild the set from upstream instead (needs Python 3 + numpy + Pillow), see
# tools/prep-plant.py and assets/README.md. That is the path for adding or re-tuning an asset;
# this script only restores the published set.
param(
    [switch]$Force,
    [string]$Url = 'https://github.com/alexander-miglis/procedural-map-generation-on-a-sphere/releases/latest/download/plant-assets.zip'
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path $PSScriptRoot -Parent
$plants = Join-Path $repo 'assets\plants'

# "Already there" means at least one glTF, not merely a directory: a half-extracted or empty
# folder should re-fetch rather than leave the app loading nothing.
$have = @(Get-ChildItem -Path $plants -Filter *.gltf -Recurse -ErrorAction SilentlyContinue).Count
if ($have -gt 0 -and -not $Force) {
    Write-Output "assets/plants already populated ($have models); nothing to fetch."
    exit 0
}

$tmp = Join-Path ([System.IO.Path]::GetTempPath()) "plant-assets-$PID.zip"
Write-Output "Fetching prop assets from $Url"

try {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    # Invoke-WebRequest's progress rendering costs more than the download on a fast link.
    $prevProgress = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue'
    try { Invoke-WebRequest -Uri $Url -OutFile $tmp -UseBasicParsing }
    finally { $ProgressPreference = $prevProgress }

    $mb = (Get-Item $tmp).Length / 1MB
    Write-Output ("  downloaded {0:0.0} MB in {1:0.0} s" -f $mb, $sw.Elapsed.TotalSeconds)

    New-Item -ItemType Directory -Force $plants | Out-Null
    # Extract to a staging dir first, so a truncated or malformed archive can't leave a
    # half-populated assets/plants behind that the "already there" check would then accept.
    $stage = Join-Path ([System.IO.Path]::GetTempPath()) "plant-assets-$PID"
    if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
    Expand-Archive -Path $tmp -DestinationPath $stage -Force

    # The archive is packed with the model folders at its root.
    Get-ChildItem $stage -Directory | ForEach-Object {
        $target = Join-Path $plants $_.Name
        if (Test-Path $target) { Remove-Item -Recurse -Force $target }
        Move-Item $_.FullName $target
    }
    Remove-Item -Recurse -Force $stage

    $models = @(Get-ChildItem -Path $plants -Filter *.gltf -Recurse).Count
    if ($models -eq 0) { throw "archive extracted but contains no .gltf; assets/plants is still empty" }
    Write-Output "  $models models in assets/plants"
}
catch {
    Write-Output ""
    Write-Output "Could not fetch the prop assets: $($_.Exception.Message)"
    Write-Output "The app runs without them -- the scatter simply draws nothing -- so this is not"
    Write-Output "fatal. Retry with tools/fetch-assets.ps1, or rebuild the set from upstream with"
    Write-Output "tools/prep-plant.py (see assets/README.md)."
    exit 1
}
finally {
    if (Test-Path $tmp) { Remove-Item -Force $tmp }
}
