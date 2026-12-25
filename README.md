# PlanetGen — procedural map generation on a sphere

A C# / SkiaSharp implementation of Amit Patel's
[Procedural map generation on a sphere](https://www.redblobgames.com/x/1843-planet-generation/).

Points are spread over a sphere, Delaunay-triangulated, and the Voronoi dual becomes the map's
tiles. Tectonic plates grow across those tiles and drift; where they collide you get mountains,
where they rift you get ocean basins. Wind carries moisture inland and rains it out over rising
ground, water runs downhill into rivers, and biomes fall out of elevation, temperature and
rainfall.

Everything is deterministic: the same seed gives the same planet on every machine and every run.

![A generated planet](docs/images/globe.png)

![The same planet on a Mollweide projection](docs/images/world.png)

## Running it

Requires the .NET 10 SDK (or newer) on Windows — the one Visual Studio 2026 ships with will do.
`global.json` asks for the 10.0 band with `rollForward: latestMajor`, so a still-newer SDK is used
as-is rather than demanding an exact match.

```
dotnet run --project src/PlanetGen.App -c Release          # interactive app
dotnet run --project src/PlanetGen.Cli -c Release -- --help # command line renderer
```

Everything the app draws with is in the repo. Where it comes from is in [assets/README.md](assets/README.md).

Any of Visual Studio 2026, JetBrains Rider and VS Code will open this repo and build it; the
shared configuration each one needs (`.editorconfig`, `.vsconfig`, `.run/`, `.vscode/`) is
committed, and per-user IDE state (`.vs/`, `.idea/`, `*.user`) is ignored.

### From VS Code

Open the folder and install the recommended extensions (VS Code will offer; they're the C# Dev Kit
and C# extensions). Then press **F5** and pick a configuration:

| Configuration | What it does |
|---|---|
| **Interactive app** | The WinForms editor, debuggable. Optimised in Debug too, because planning the towns takes several times as long without. |
| **Interactive app (step through code, slow)** | Same without optimisation, for following code line by line. Towns take a minute and a half to appear. |
| **Interactive app (Release)** | The Release build. |
| **CLI: default globe** | Renders `planet.png` in the workspace root. |
| **CLI: Mollweide world map** | A 2000×1080 world map with the legend. |
| **CLI: mesh and plates debug view** | Coarse mesh with the triangulation, cell edges, plate boundaries and wind drawn on top — the view to use when debugging geometry. |
| **CLI: ask me for settings** | Prompts for seed, region count, projection, colour mode, size and output path. |
| **Attach to a running process** | Attach the debugger to an already-running instance. |

`Ctrl+Shift+B` builds. Other tasks (`Ctrl+Shift+P` → *Run Task*) cover Release builds, clean,
`dotnet watch` on the app, a sample render, and dumping the full `--help` option list.

For any flag not covered by a launch configuration, run `planetgen` from the terminal — every
option is listed by `--help`.

### From Visual Studio 2026

Open `PlanetGen.slnx` — the XML solution format, which Visual Studio 2026 reads and writes
natively. The WinForms app needs the **.NET desktop development** workload; `.vsconfig` declares
it, so Visual Studio offers to install anything missing on first open. Set **PlanetGen.App** as the
startup project (**PlanetGen.Cli** for the renderer — its arguments go in *Debug → General → Open
debug launch profiles UI*), pick **Release** for anything above ~25k regions, and press **F5**.

There is no `.sln`: the solution is `.slnx` only, so `dotnet build` in the repo root stays
unambiguous. Everything that referenced the old file (`.vscode/tasks.json`,
`dotnet.defaultSolution`) points at the `.slnx`.

### From JetBrains Rider

Open the folder or `PlanetGen.slnx`; Rider restores and builds with no extra setup. The run
configurations in `.run/` are shared, so they show up in the toolbar dropdown straight away:

| Configuration | What it does |
|---|---|
| **Interactive app** | The WinForms editor, debuggable. |
| **CLI: default globe** | Renders `planet.png` in the repo root. |
| **CLI: Mollweide world map** | A 2000×1080 world map with the legend. |
| **CLI: mesh and plates debug view** | Coarse mesh with the triangulation, cell edges, plate boundaries and wind drawn on top. |
| **CLI: --help** | Dumps the full option list. |

Unlike the VS Code launch profiles there is no separate Release variant of each: Rider's run
configurations follow the solution configuration in the toolbar, so flip that to **Release** and
the same entries run the optimised build. Rider honours `.editorconfig`, so its formatter agrees
with Visual Studio's — leave *Editor → Code Style → Enable EditorConfig support* on.

The PowerShell verification scripts (`tools/goldens.ps1`, `tools/pan-test.ps1`) are terminal-run in
every IDE; they need a Release build of `PlanetGen.App` first.

### Interactive app

A window with the map on the left and every control on the right. Drag the map to rotate it,
scroll to zoom, press `F11` for full screen (`Esc` leaves it), `F5` for a new planet and `Ctrl+S` to save a PNG. Generation runs on a background
thread and is debounced, so dragging a slider re-renders continuously without freezing the UI.
Settings can be saved to and loaded from JSON presets.

The rivers, towns and roads of a planet are planned while you look around, which takes 10 to 20 seconds. The corner
of the picture says so. When it is done the list under *Places* fills, and if you have not moved by then you are taken to
the largest city. The first start on a computer, and the first after a new graphics driver,
takes about half a minute longer: the driver compiles the shaders then, and the window says so.

![The interactive app](docs/images/app.png)

### Command line

Every generation and render setting is a `--kebab-case` switch, listed with its default and
description by `--help`. The help text is generated from the option types themselves, so it can't
drift out of date.

```
planetgen --seed 7 --point-count 25000 --sea-level 0.15 -o earthlike.png
planetgen --projection Mollweide --size 2000 --show-legend
planetgen --projection Equirectangular --width 2048 --height 1024 --show-graticule
planetgen --color-mode Plates --show-plate-boundaries --show-wind
planetgen --spin 60 -o frames/globe.png          # 60 frames of a full rotation
planetgen --preset arid.json --size 4000 -o big.png
```

## How it works

### 1. Points on a sphere

A Fibonacci (golden-angle) spiral lattice spreads N points near-evenly over the sphere, with
optional jitter to break up the visible spiral regularity.

### 2. Delaunay triangulation

Stereographic projection maps circles to circles, so the planar Delaunay triangulation of the
projected points *is* the spherical Delaunay triangulation of the originals. The points are
projected to a plane, triangulated with a C# port of Mapbox's
[Delaunator](https://github.com/mapbox/delaunator), and the result is lifted back.

A stereographic projection can't represent its own pole, so before projecting, the whole point set
is rotated until region 0 sits exactly on it. That region is left out of the planar triangulation
and stitched back in afterwards by fanning the convex hull onto it. The result is a closed mesh:
every half-edge has an opposite, so every circulation terminates and there are no special cases
downstream.

[`SphereMesh`](src/PlanetGen.Core/Geometry/SphereMesh.cs) exposes the dual mesh using Red Blob
Games' naming — regions (`r`), triangles (`t`) and sides (`s`) — with pre-built adjacency so the
generation stages are plain array walks.

![Mesh, dual cells and wind](docs/images/mesh.png)

### 3. Tectonic plates

Plate seeds are picked at random and grown with a *randomised* breadth-first fill, which gives
ragged organic outlines rather than clean Voronoi polygons. Each plate gets a random rotation axis
— its drift velocity at a point is `axis × point` — and a coin flip for oceanic vs continental
crust.

Every region touching a different plate measures how fast the two are closing. The sign of that
convergence plus the two crust types decide what the boundary becomes:

| | converging | rifting |
|---|---|---|
| ocean / ocean | island arc | deep basin |
| continent / continent | mountains | — |
| ocean / continent | coastal range | passive margin |

![Tectonic plates and their boundaries](docs/images/plates.png)

### 4. Elevation

Elevation is not noise — it's interpolated from the graph distance to three seed sets (mountains,
coastlines, ocean trenches) using the article's formula, then perturbed with 3D simplex noise
sampled directly on the sphere so there is no projection distortion or seam.

![Elevation](docs/images/elevation.png)

### 5. Rainfall

Each region gets a wind direction, either Earth-like alternating latitude bands or one constant
direction. Air is advected downwind, topped back up to saturation over water, and rains out at a
background rate plus an orographic bonus wherever it has to climb.

Two details matter here, and both were found by looking at the output:

- **Rain rate is the wrong thing to colour by.** It spikes by two orders of magnitude on the first
  land cell of every coast and collapses immediately inland, so every continent came out as desert.
  The *carried humidity* falls off smoothly with distance from the sea and still drops sharply on
  the lee side of a range, so rain shadows survive without the coastal ringing.
- **The orographic term has to run on smoothed terrain.** Driven by the raw elevation field, every
  one-cell noise bump triggers rain, which strips the air within a few cells of any coast.

Rainout is expressed per radian travelled and the iteration count is derived from the mesh
spacing, so changing the point count doesn't silently change the climate.

![Rainfall](docs/images/rainfall.png)

### 6. Rivers

Rivers run along Voronoi cell edges, i.e. from one triangle centre to the next. Drainage is
assigned by flooding outward from the ocean in order of increasing elevation: because every land
triangle is first reached from something lower than itself, the result is a spanning forest rooted
in the sea with no local minima to trap water, so no depression-filling pass is needed. Discharge
is then accumulated by walking the visit order backwards.

### 7. Biomes

A Whittaker-style lookup on temperature (from latitude and altitude) and moisture, using the
mapgen2 palette.

## Projections

| | |
|---|---|
| **Globe** | Orthographic. The far side is culled; cells straddling the limb are clamped onto it so they don't fold back over the visible face. |
| **Equirectangular** | Plate carrée. Simple, but badly distorted at the poles — at 88° a cell projects to roughly 45×1 pixels, which reads as horizontal hatching. That's the projection, not a bug. |
| **Mollweide** | Equal-area, so continent sizes compare honestly. |

Both flat projections have to handle cells that cross the antimeridian or contain a pole. Ring
longitudes are unwrapped by accumulating step-to-step deltas; the total winding is zero for an
ordinary cell and ±2π for one that encircles a pole, which is the only case where sorting the
vertices by longitude is the right thing to do.

## Layout

```
src/PlanetGen.Core        generation — no rendering dependency
  Maths/                  Vec3, seeded PRNG, 3D simplex noise
  Geometry/               Delaunator port, SphereMesh
  Generation/             PlanetOptions, and the pipeline as partials of Planet
  Civilization/           realms, settlements, roads and sea lanes, planned on the mesh
  Landscape/              the same at ground level: rivers, canals, carriageways, fields
  Landscape/Towns/        street plans, walls, quays and buildings of each town
  Society/                who lives there, what they do all day, trade and war
src/PlanetGen.Rendering   SkiaSharp renderer, projections, palettes, presets
  Medieval/               buildings, ships, carts and people, modelled in code
  Nature/                 trees, plants and stones, and where they grow
  Caves/                  where caves are and what shape they have
  Wildlife/               wild animals and the sea floor, modelled in code, and where each lives
src/PlanetGen.App         interactive WinForms app and the OpenGL surface view
src/PlanetGen.Cli         headless PNG renderer
tools/                    asset preparation, golden pictures, camera and cave checks
```

`PlanetGen.Core` targets `net10.0` and has no package dependencies, so the generator can be reused
without Skia.

## Notes and deviations

- **Plate drift** uses a random rotation axis per plate (velocity = `axis × position`) rather than
  the article's fixed direction toward a neighbour. It's the same idea, but rotation is how plates
  actually move on a sphere and it gives more variety along a single boundary.
- **Triangle centres** are the normalised centroid of the three region points, not the true
  circumcentre. Adjacent cells then share exactly the same corners, so the tiling stays watertight.
  (Verified: the dual cell solid angles sum to 4π to within 1e-6.)
- **Rainfall** is the largest departure. The article's model is deliberately simple; the advection
  scheme here is described above.
- **Rivers are suppressed on permanently frozen ground** — ice sheets carry glaciers, not rivers.
- The custom `SkiaCanvas` control exists because `SkiaSharp.Views.WindowsForms` only publishes its
  .NET assets under a Windows-version-specific target (`net8.0-windows10.0.19041`); on a plain
  `net10.0-windows` target NuGet silently falls back to the net462 build and drags in OpenTK.

## Performance

Measured on a warm JIT (Release). The numbers below were taken on .NET 8, before the retarget to
.NET 10, and haven't been re-measured. The per-region stages of generation are parallelised;
timings on a loaded machine vary by ±20%.

| regions | generate | render 900×900 (CPU) |
|---|---|---|
| 2,000 | 12 ms | 21 ms |
| 20,000 | 69 ms | 46 ms |
| 80,000 | ~310 ms | 129 ms |

### Rendering backends

The app prefers the GPU and falls back to CPU raster automatically. The status bar shows which one
is live and how many pictures a second it makes; `PlanetGen.exe --probe-backend` reports it without opening the
window.

Frame times for a full-quality 3510×2160 frame (all overlays on):

| regions | CPU raster (polygons) | GPU (polygons) | GPU (continuous terrain) |
|---|---|---|---|
| 8,000 | 172 ms | 22 ms | 15 ms |
| 25,000 | 159 ms | 52 ms | 23 ms |
| 80,000 | 300 ms | 142 ms | — |

With polygons the GPU win shrinks as the mesh grows, because the remaining cost is Skia tessellating
one path per cell on the CPU rather than rasterisation. Batching the cell fills into a single
`DrawVertices` call is the lever there.

Continuous terrain sidesteps that entirely — the surface is one full-screen shader pass whose cost
does not depend on the region count at all, so it is both the better-looking and the faster path. The
residual difference between 8k and 25k above is just the vector river and coastline overlays.

Interaction stays responsive independently of this: the CPU path renders a reduced-resolution
preview while you drag and refines to a full-resolution frame on a worker thread once you stop, and
ordinary repaints are served from the cached frame rather than re-rendered.

**SkiaSharp is pinned to the 3.x line on purpose.** 4.151.1 reimplements the mutable `SKPath` API as
a shim over the new immutable `SKPathBuilder`, which measured about 2× slower for this renderer's
many-small-paths workload (25k regions at 4K: 159 ms on 3.119.4 versus 316 ms on 4.151.1). Moving to
4.x wants the `DrawVertices` change above first.

## Continuous zoom

Beyond the article: the globe can be rendered as a continuous surface evaluated per pixel instead of
as one filled polygon per Voronoi cell, so zooming in keeps revealing finer terrain rather than
magnifying hexagons. Enabled by default for the globe in biome colour mode; the *Continuous terrain*
section in the app turns it off and tunes it.

How it works:

1. **Bake** ([FieldTexture.cs](src/PlanetGen.Rendering/FieldTexture.cs)) — elevation, moisture and
   temperature are drawn into an equirectangular texture as Delaunay triangles with one colour per
   vertex, so Skia interpolates them barycentrically. This is the step that turns the Voronoi mosaic
   into a smooth field: sampling it gives a value anywhere on the sphere, not a per-cell constant.
2. **Evaluate** ([ContinuousTerrain.cs](src/PlanetGen.Rendering/ContinuousTerrain.cs)) — an SkSL
   fragment shader unprojects each pixel onto the sphere, samples the baked field for the large-scale
   tectonic and climate structure, and adds fractal octaves on top. Biome colours come from a baked
   lookup table so the shader classifies exactly as the CPU renderer does.
3. **Refine with zoom** — the octave count is derived from the globe's on-screen radius, so closing in
   brings more octaves into play. Two details matter: octaves fade in *fractionally* rather than
   switching on, and each octave only ever adds higher frequencies (amplitudes are fixed per octave,
   not renormalised), so coarser terrain never shifts underneath you while you zoom.

Detail is not uniform noise. Its amplitude and ridge character are masked by the tectonic base
elevation plus a low-frequency variety mask — highlands break into ridged mountain ranges while
plains stay gentle — the layered-noise-with-modifiers approach from heightmap terrain generators
(cf. Seed of Andromeda's terrain articles).

### Erosion and terrain archetypes

Two things give the landscape its variety, both baked once per planet and inherited by every
renderer through the atlas:

**Hydraulic erosion** ([HydraulicErosion.cs](src/PlanetGen.Rendering/HydraulicErosion.cs)) runs a
stream-power solve over the whole sphere on a 256-per-face cube grid, with neighbours resolved
*across* face boundaries, so drainage flows over cube edges as it would over the real sphere. This
is the one process that produces *dendritic* valley networks — branching systems that converge
downhill — which noise cannot imitate, because noise has no notion of where water goes. Two details
decide whether it does anything: the mesh field is smooth, and eroding a smooth surface yields
smooth straight drainage, so a few octaves of noise are stirred in first to give the flow something
to find; and erosion lowers land, which would silently raise sea level, so the mean land elevation
is restored afterwards. Measured on the default seed: mean elevation change 0.017, deepest incision
0.33, land fraction 37.6% → 39.2%.

**Terrain archetypes** ([ArchetypeClassifier.cs](src/PlanetGen.Rendering/ArchetypeClassifier.cs))
assign every region a *blend* of alpine / dune-sea / mesa / badlands, with whatever is unclaimed
staying ordinary rolling country — derived from the planet's own elevation, moisture and
temperature plus a slow variety mask so climate alone does not make whole continents uniform. The
shader blends their noise **parameters** (ridge sharpness, amplitude, mesa terracing, dune
anisotropy along the local wind, domain-warp strength) rather than evaluating one operator per
archetype, so cost stays at a single fractal evaluation. Coverage on the default seed: rolling 71%,
alpine 20%, dunes 3.2%, mesa 3.1%, badlands 2.4% — and one exemplar of each is in the golden set,
so a drift that makes them stop looking like different places fails the regression.

Domain warping uses the gradient the derivative noise already returns as its warp vector, which
costs one extra evaluation instead of three.

### Rivers

Rivers are chained into source-to-mouth polylines, fractally displaced and Chaikin-smoothed
(deterministic in the seed), so they meander instead of zigzagging along Voronoi cell edges — the
"hexagon" look the raw mesh segments produce. Their widths converge to physical kilometres as you
zoom. The smoothed network is also rasterised into a river texture the terrain shader samples: it
carves valleys, damps detail noise along channels so they stay open, and tints the corridors. The
vector coastline overlay is dropped under continuous terrain, since the shader draws its own
detail-refined coast.

### Deep zoom precision

Zoom reaches ~2,000,000× — metre scale on an Earth-sized planet. Two things make that work in a
single-precision shader: pixels are unprojected as *offsets from the camera centre* (never
normalising a near-unit vector, which is where the mantissa dies), and the camera's noise-lattice
coordinates are computed per octave in double precision on the CPU and passed as anchors, so the
shader only ever handles small deltas. Verified by cross-correlating renders before and after a
sub-pixel-scale camera pan at 100,000×: the terrain translates rigidly (single sharp correlation
peak, near-zero residual) instead of "swimming".

## Surface view: standing on the planet

Set *Projection* to **Surface** (or `--projection Surface` on the CLI) for a first-person
perspective from the ground — horizon with visible planetary curvature, sky, sun, soft terrain
shadows, aerial-perspective fog. Drag looks around, the wheel changes your height, and the *Surface
view* section sets heading, pitch, field of view and terrain exaggeration.

### Two renderers, one world

The surface view has two implementations fed by identical inputs (baked tectonic/climate fields,
river valleys, biome LUT, double-precision octave anchors):

- **Raw OpenGL** (`GlSurfaceRenderer`, via the Silk.NET bindings on the app's own GL context) — the
  primary path. 220-step march against a 16-octave erosion-shaped fBm (analytic-derivative noise,
  gradient-damped so slopes carve smooth while crests stay crisp), penumbra sun shadows, slope-based
  rock/snow/biome materials, sky with sun and warm-tinted distance haze. ~13 ms/frame at 720p,
  ~50 ms at 1440p on a discrete GPU; the march-step and octave constants are the quality/speed dial.
- **SkSL fallback** (`SurfaceView`) — used when raw GL is unavailable. SkSL enforces a program-cost
  budget of ~200 noise evaluations (measured empirically: it prices loops at body × trip-count), so
  this version marches a 4-octave silhouette and shades with 10 octaves. It exists so the feature
  works everywhere; the GL path exists because that budget is a hard ceiling on landscape drama.

Where quadtree-mesh planet engines (the CESCG planet-rendering paper, cube-sphere quadtrees, octree
marching-cubes planets) get level of detail by subdividing geometry near the camera, both renderers
apply the same idea per ray sample: octave count follows the sample's distance. No geometry is
built — the trade is that there is no collision mesh to walk on.

The camera plants itself on ground the shader itself measures, so it can never spawn underground
however the fractal detail falls.

### Controls & iteration

- **Globe:** left-drag *grabs* the planet — the point under the cursor follows the cursor exactly
  (verified sub-pixel), under any roll, at any latitude, including drags across the poles.
  **Right-drag vertical is one continuous tilt/zoom gesture**: pull up to dive — the view zooms
  in and, past ~200×, pitches off nadir into the perspective surface renderer without ending the
  drag; pull down to zoom back out. Right-drag locks to its dominant axis a few pixels in, so
  tilting never smears into rolling. Right-drag horizontal rolls; wheel zooms.
- **Surface:** left-drag looks around, following the mouse in screen space whatever the roll;
  right-drag vertical tilts (past straight-down it hands back to the globe and keeps zooming out
  in the same motion); right-drag horizontal rolls. Wheel raises/lowers the eye.
  In the air it keeps its height above the sea, and hills pass by below (`Altitude`); from 3 m down it walks.
  **WASD walks and strafes** (speed goes by the height over the ground, Shift sprints) — works on the globe
  too, panning at the visible scale. F5 randomises the seed; Ctrl+S saves a PNG.
- **Under water:** over the sea, keep going down with the wheel or **Q** and you dive. **W** then swims the
  way you look, **E** rises and leaves the water at the top, **Q** sinks, and Shift swims faster.
- **Full screen:** `F11`, `Alt+Enter` or the button in the panel; the same or `Esc` to come back.
- **One step for every picture** (`MainForm.Frames`): keys, mouse and clock move on together, once each time the
  screen is refreshed, and by equal steps. Speed eases in and out, and a walker's eye follows the ground smoothly.
- *Keep it smooth* (`Sharpness`) draws the surface view a little smaller when the graphics card cannot keep up with
  the screen, down to half, and full size again as soon as it can. It goes by the time the card itself needs.
- **Edges are smoothed over time** (`GlSurfaceRenderer.Steady`): each picture is taken a fraction of a pixel off the last
  and laid over what the earlier ones showed of the same place. Golden pictures are taken without it.
- The gesture mapping lives in `CameraController` and is covered by a numeric test harness —
  29 checks: grab tracking, roll decompositions, pole crossing, axis locks, both seam
  transitions mid-gesture, and WASD direction/speed.
- *Quality* (Fast / Balanced / Ultra) trades march depth, octave count and shadow steps.
- Terrain textures are **cube-sphere atlases** (six gnomonic faces, `CubeMap.cs`) — this is what
  removed the flat disc caps at the poles, which were the equirectangular bake smearing the
  pole-encircling triangles it could not represent.
- Detail runs to 26 octaves (~10 cm wavelengths) with banded persistence (0.50/0.55/0.68), so new
  structure keeps arriving as the camera descends — flat 0.5-persistence fBm starves fine scales.
- **Shader hot-reload:** drop a GLSL file at `shaders/surface.frag` next to the exe to override
  the embedded fragment shader; it recompiles within half a second of saving, and keeps the old
  program on compile errors.
- **Golden set:** `tools/goldens.ps1 -Out goldens/current -Baseline goldens/baseline` renders the
  canonical vantages and diffs them; re-renders are byte-identical (the pipeline is fully
  deterministic), so any nonzero drift is a real change. All vantages render in one run of the app
  (`--probe-list`), which plans the planet once for all of them.
- **Pan-rigidity test:** `tools/pan-test.ps1` checks that the terrain does not change shape as the
  camera moves. A golden is one static frame, so it can only catch terrain that renders *wrongly* —
  it structurally cannot catch terrain that renders correctly and then slides underfoot. The test
  renders each vantage twice from near-nadir, separated by a small eastward step, and
  cross-correlates: rigid terrain has a deep minimum at exactly the predicted pixel shift, swimming
  terrain gives a flat profile because no shift maps one frame onto the other.

### Rendering lessons this path collected (all found by rendering, not by review)

- **GPU bilinear filtering quantises sub-texel weights to ~8 bits.** With ~10 km texels that is
  ~40 m height steps — a world-aligned grid stamped into the terrain. The GL renderer therefore
  does bilinear filtering manually (`texelFetch` + float `mix`). Skia's own sampler filters in full
  float, which is why the SkSL twin never showed it.
- **A 90°-per-octave lattice rotation is no rotation at all** (R⁴ = identity): every fourth octave
  re-aligns, and ridged noise — whose crests sit on lattice planes, since gradient noise is zero at
  corners — reinforces into a visible grid. The per-octave rotation is now ~61° about a skew axis.
- **`fract(sin(...))` screen hashes produce structured moiré on large fragment coords** (notably on
  AMD); the march jitter uses interleaved gradient noise instead. Second lesson from the same
  jitter: it may offset only the march **phase** (the starting t within the first step). Scaling
  every step's growth by it compounds a per-pixel hit-depth offset that prints the dither
  pattern's diagonal iso-lines onto the ground and stipples every silhouette.
- **Clearance-based step acceleration must respect the worst-case slope.** With 2.5× vertical
  exaggeration, terrain slopes approach 1 in ray units; accelerating by 0.9× the vertical
  clearance stepped clean over thin ridges (white speckle halos along crests). 0.45× is safe.
- **Use the numerically stable quadratic root.** The sea plane is `alt(t) = 0`, solved per ray.
  The textbook `(-b - sqrt(disc)) / 2a` becomes `(1 - 1) / 0` for near-nadir rays as the curvature
  term vanishes: it returned garbage, failed its `> 0` test, and those rays fell back to a 318 km
  hit distance — full haze, so looking straight down at water produced a light disc ringed with
  dither. `q = (sqrt(disc) - b) / 2` sums two positives and the near root is `c / q`, which also
  degrades gracefully into the linear case instead of needing a special branch.
- **Never compute `1 - cv²` when `cv` approaches ±1.** The ray's curvature term now comes from the
  tangential component, `0.5 · |dir − camPos·cv|²`, which keeps its significant digits at nadir.
- **A shortcut that skips sampling must not skip geometry.** Accepting "water" as soon as a march
  step passed the sea plane never sampled the coastal land lying between the previous sample and
  the shore, so sea-coloured stripes slashed across coasts. Clamping the step *to* the sea plane
  keeps the bracket intact and lets the normal bisection resolve whatever is inside it.
- **Cover every material in the golden set, not just the common one.** All seven original goldens
  were land; three consecutive sea-surface bugs shipped unseen because nothing rendered water.
  There are now nadir-over-ocean, sea-level and coastal vantages.
- **March and shade the same surface.** Shading fine detail onto coarser marched geometry, with
  exaggerated normals, turns the mismatch into banding. Tested again from the other direction:
  deliberately coarsening the marched geometry below the shading LOD did not fix close-range
  artifacts and made the mismatch worse. Both must be band-limited together.
- **The shading normal needs its own Nyquist margin.** `lodFor` places the finest octave at about a
  two-pixel wavelength, and the normal is a finite difference over a 1.5-pixel baseline — sampling
  a signal at its own Nyquist rate. The result was diagonal streaks smeared down slopes at close
  range, which look like marching artifacts and are not: coarsening the normal alone, with the
  geometry untouched, removes them completely. The normal now backs off two octaves (`lod - 2`),
  putting its finest content near an eight-pixel wavelength. The general lesson is that a
  procedural normal is a bump map without mip-maps, so the filtering that a sampled normal map gets
  for free has to be done by hand — by *not generating* detail past what the footprint can resolve.
- **An anchored-noise sample must advance its delta at exactly the frequency its anchor was baked
  at.** The Phase 2 domain warp reused octave 0's anchor (baked at `detailFreq`) while stepping by
  `detailFreq · 0.4`. The camera term and the delta term then scaled differently, so the sampling
  coordinate became `0.6·camPos·f + 0.4·P·f` — a function of the camera, not just the world point.
  The warp field slid as you walked, dragging terrain with it by roughly 300 m per kilometre
  travelled: the whole landscape wobbled. The fix was to sample a warp anchor baked at its own
  frequency (`WARP_FREQ`, the mask anchor `ComputeAnchors` was already producing and the renderer
  was discarding). Splitting a coordinate into a precise anchor plus a small delta is what buys the
  2,000,000× zoom, and this is its standing hazard — the two halves must always agree on scale.
- **Test the invariants, not just the frames.** This bug was invisible to a fifteen-vantage golden
  set because every golden is one static camera. It needed a test that *moves* the camera; see
  `tools/pan-test.ps1`. When a renderer's correctness depends on something staying constant, a
  regression test has to vary the thing it is supposed to be constant under.
- **Adaptive quality must not be allowed to touch geometry.** The interactive path used to drop to
  the Fast tier while dragging or walking, and the tier sets the fractal's octave cap — so the
  terrain fell from 26 octaves to 12 mid-stride and sprang back on release. Worse, `pixAng` (the
  divisor in `lodFor`) was derived from the *render* target, so halving resolution silently shed
  another whole octave: reduced resolution was changing the landscape's shape, not just its
  sharpness. Motion now never changes the octave cap, and `pixAng` is pinned to the display size,
  which leaves resolution as a pure sharpness trade. It also only engages when a full-detail frame
  has been *measured* too slow to be interactive, so at ordinary window sizes moving and standing
  still are pixel-identical. The general rule: an adaptive-quality lever may spend sampling rate,
  never the definition of the surface.

### Limits of it

- **Globe projection, biome colour mode only** for continuous terrain; flat projections and
  diagnostic colour modes still use the polygon renderer.
- **Surface view is a vista, not a walk**: no collision. A quadtree mesh engine is the road past
  that.
- **River banks at extreme zoom on the globe** are limited by the smoothed polyline resolution
  (roughly kilometre-scale chords), so vector river width is capped and the baked valley carries the
  scale beyond that. In the surface view the rivers are traced again on the ground.
- Detail perturbs elevation, and temperature through the lapse rate, but not moisture — so a small
  area at extreme zoom tends towards a single biome.

### The improvement roadmap

The renderer is layered so each stage can be upgraded in isolation: bakes (tectonics, climate,
rivers) → GL textures → height function → march → materials → atmosphere. The highest-leverage next
steps, roughly in order of drama per effort:

1. **Hydraulic erosion on the baked height field** (CPU, once per planet): stream-power erosion
   gives real dendritic valley networks that no amount of noise can fake, and every renderer
   inherits it through the bake.
2. **Fine-scale moisture/biome variation** so extreme close-ups stop being one biome.
3. **Clouds and time-of-day** (sun position is already a uniform; the sky model is one function).
4. **Water animation and reflections** in the surface view.
5. **A quadtree mesh engine** for collision and true walking — the height function it needs is
   exactly the one already implemented and verified.

Terrain archetypes, one exemplar each — same planet, same seed, same shader:

| Alpine | Dune sea |
|---|---|
| ![Alpine](docs/images/arch-alpine.png) | ![Dunes](docs/images/arch-dunes.png) |

| Mesa / plateau | Badlands |
|---|---|
| ![Mesa](docs/images/arch-mesa.png) | ![Badlands](docs/images/arch-badlands.png) |

The interactive app stays responsive by generating on a background thread, debouncing slider
changes, and dropping per-edge overlays while you drag.

## The settled world

The surface view is inhabited: walled towns, ports, villages and lone farms, with roads, bridges,
canals and shipping between them. All of it follows from the seed and the ground, and nothing is
stored. The *Places* section of the panel lists cities, ports, river towns, lakes, volcanoes and
islands, and finds the nearest cave.

| Market day | The same town from the air |
|---|---|
| ![Market day](docs/images/world-market.jpg) | ![The same town from the air](docs/images/world-town.jpg) |

| After dark, in the Slavic realms | A lost temple |
|---|---|
| ![After dark](docs/images/world-night.jpg) | ![A lost temple](docs/images/world-ruin.jpg) |

| Cliffs | High mountains |
|---|---|
| ![Cliffs](docs/images/world-cliffs.jpg) | ![High mountains](docs/images/world-mountains.jpg) |

### Planned from afar, built from near

The work is split by distance, because a planet's worth of streets would never fit in memory.

- **On the mesh, once per planet** (`Civilization`): where people can feed themselves, where a
  harbour or a river makes a town worth having, which realm it belongs to, and which towns trade.
  Every site is checked against the ground that will really be drawn, since the drawn coast can lie
  tens of kilometres from the mesh's.
- **On the ground, when the camera comes near** (`SettledLand.Around`): the bends of the river, the
  line of the road, the street plan and the hedges. Each piece is a pure function of the seed and the
  place, so it does not matter which way you came, and leaving and returning changes nothing.
- **Everything that moves is a function of the clock.** Where a cart, a baker or an army is follows from
  the time, and is not carried from frame to frame. So there is nothing to simulate while nobody is
  looking, and any moment of any day can be looked at without playing up to it.

Seed 12345 at 120,000 regions has about 6,000 settlements, 1,050 lakes and 11,400 islands. The plan
takes several seconds and runs in the background; the bare land is shown until it is ready.

### Water

- **Rivers** rise in the mountains and are routed along the valley floor by a path search that makes
  leaving it expensive. They swing where the land is flat, run straight and rough where it is steep,
  and are cut into the terrain together with their banks and flood plain.
- **Lakes** lie in hollows along them, at the river's own level.
- **Canals** come in two sorts: a side cut past a river town's bend, and a link from an inland town to
  the nearest navigable water. Water does not climb, so each is a flight of level pounds with locks
  between, and the gates open when a boat arrives.

### Roads, towns and farms

- **Roads** avoid steep ground, share the way where two run side by side, and cross water where it is
  narrow. Up to a certain width a crossing gets a bridge; beyond it, a ferry.
- **Towns** grow from the roads that meet there: a market, a church, burgage plots along the streets,
  a wall and gates round the richer ones, quays and jetties where there is deep enough water.
- **Five ways of building** (`Culture`): English, Norse, French, Slavic and Iberian realms each have their
  own houses, churches, gates and walls. The larger a town, the more it has to show: statues, obelisks,
  fountains and parks, then cathedrals, palaces and triumphal arches.
- **Streets are mixed** (`TownDraft.Quarters`): narrow houses, wide ones, corner and tower houses, arcades, courtyards and
  tenements stand between bakeries, breweries, bathhouses, workshops, granaries, almshouses and stables, richer towards the
  market and poorer towards the wall. Each kind has up to sixteen models of its own in each of the five ways of building.
- **Farmland** surrounds the towns and the scattered farms, in strips and hedged fields whose crops
  depend on the climate. Many of the larger islands have a fishing hamlet with boats on the beach.
- **Lighthouses** (`Seamarks`) stand where ships need them: braziers on poles, stone towers with an open
  fire. Every lone building has a way to it, and on an island that way leads to a landing (`Byways`).

### The people

Click somebody in the street to see who they are. *People* in the panel lists what is about to happen in
the town, and clicking a line takes you there just before it does.

- **Up close** (`PersonRenderer`) everybody has a face of their own, hair, and the clothes of their trade and
  rank. Beyond some thirty metres they are the simple figures of the crowd.
- **Townspeople** (`Society/TownLife`) have a home, a family, a trade, a temper and a week: work from
  Monday to Saturday, market on Wednesday and Saturday, church and the tavern on Sunday. Ask where
  somebody is at any hour and the answer is the same whether or not they were being watched.
- **Their days are full** (`TownLife.Days`): a grown-up has some thirty-five things to do in a day, a child some twenty-five. A baker
  wakes the oven, sifts, kneads, shapes and sells; there are meals at the family's own hours, errands, prayers, quarrels
  and courting. The card says what somebody is at now and lists the whole of their day.
- **Children** go by their age. Small ones stay near the house. A few bigger ones have school by the church in
  the mornings, the others help with water, firewood, sheep and crows, and at eleven or so many are apprentices.
  In between they roll hoops, fight with wooden swords, dance in a ring and play tag.
- **Trouble**: some have no home and drift about, a few steal now and then, and guards walk their rounds,
  run after thieves and move beggars on.
- **Chimneys smoke** (`TownLife.Fires`) when a fire has just been lit or fed: about one in five at any time of the day,
  each in spells of its own, more on a winter evening and few at night.
- **Trade** (`TradeNetwork`): every place sells what its land yields and buys what it lacks. Twenty-six
  goods go by cart, packhorse, drove and ship along the roads and sea lanes. Click a cart to see its load;
  *What is traded* draws the routes on the maps.
- **Soldiers** (`WarCampaigns`): towns of more than three thousand keep a company, which drills, patrols and
  escorts merchants. Where two realms are at war an enemy company comes up the road, camps, and is met in
  the field.

### The land around them

- **Woods, swamps and stones** (`Rendering/Nature`): 33 kinds of tree, bush, reed and stone, chosen by
  climate, height, slope and water. They are grown in code and sown the same way every time. Far ones are
  pictures the graphics card takes of the near ones.
- **Rock** is one of granite, sandstone, basalt, limestone or schist, according to the country, with scree
  below it and turf between. Beaches take their sand from the rock behind them, and are white in the
  tropics where there is coral.
- **Ruins** (`Ruins`) lie away from the towns: Egyptian ones in deserts, overgrown temples and statues in the
  tropics, colonnades and theatres in warm dry lands, castles and abbeys in mild ones, barrows and
  standing stones in the north. A footpath leads to each, or a cart road if a village is near.

### Wild animals

146 kinds, listed under *Animals and the sea* in the panel, which takes you to the nearest. Click an animal to read
about it.

- **Where each lives** (`Wildlife/Ecology`) follows from warmth, rain, height, slope, woods and water: reindeer and
  musk oxen on the tundra, lions, zebras and elephants on the savanna, camels and fennecs in the desert,
  ibex and snow leopards in the mountains, gorillas and toucans in the rainforest, penguins on southern ice and polar
  bears on northern.
- **What they do** (`WildlifeScene`) is a function of the clock, like everything else that moves. Herds graze, walk
  on and lie down, some of them run from whoever comes too close, eagles circle and geese cross the sky.
- **What they look like** is modelled in code (`Fauna`), male, female and young, in eight poses for every motion, with
  fur, feathers and scales drawn by the program itself.

### Under the sea

- **The coast and the deep** have different fish. Over the shelf there are cod, herring, seals and crabs, or in warm
  water a coral reef with its own. Tuna, sharks, sunfish and whales keep to the open sea, and lanternfish, anglerfish
  and giant squid to the dark below it.
- **The sea floor** (`SeabedScene`) has coral reefs, forests of kelp, meadows of seagrass, sponges, shipwrecks, hot
  springs in the deep and the bones of whales. The panel finds each of them.
- **Light** (`DepthsGlsl`) goes with depth, red first and blue last. Near the top the sun flickers over the bottom, and
  in the dark a lamp comes on.

### Weather and the calendar

- **Weather** (`WeatherMap`) comes and goes over the whole planet as the climate has it: clear, fair,
  overcast, rain, thunderstorm, snow, blizzard and fog. It drives the wind and the sea. *Weather* in the
  panel overrules it.
- **From space** the clouds are weather systems: fronts, fields of small ones and high ice, with light on their
  tops and shadows on the land. Between 13 and 30 km up they pass into the clouds one can fly through.
- **The clock** runs at thirty times real time, so a day takes 48 minutes; *Day speed* changes that. The
  year has 96 days, and winter brings snow to the ground and smoke to the chimneys.

### Islands, volcanoes and caves

- **Landmarks** (`LandmarkField`) add shapes the tectonic mesh is too coarse for: islands from under a
  hundred metres to over a hundred kilometres across, atolls, cones and shield volcanoes from extinct
  to erupting. They are placed large to small, and each is tested against the ground with the larger
  ones already standing.
- **Caves** are of six kinds: hillside, sea cave, gorge, limestone, sinkhole and lava tube. They can be
  walked into. The terrain is a height field and cannot overhang, so it is cut away inside the mouth
  and the passage is a mesh of its own. `tools/cave-check` measures how well caves fit the drawn
  ground; run without arguments, it lists its modes.

### Two copies of the ground

The graphics card draws the terrain, and the processor needs the same heights to put a church on it.
So the height function exists twice, in GLSL and in C# (`SurfaceQuery`, `LandmarkField`,
`Earthwork`). **Change one and you must change the other.** Set `PLANETGEN_PARITY=1` and run
`PlanetGen --probe-backend report.txt surface shot.png 1280 720 120000 100 12345 <lat> <lon>
<heading> <pitch> <eye>` to have the report compare the two at that place.

## Credit

The algorithm, the terminology and the biome palette come from Amit Patel's
[Procedural map generation on a sphere](https://www.redblobgames.com/x/1843-planet-generation/)
and his [dual-mesh](https://github.com/redblobgames/dual-mesh) and
[mapgen2](https://github.com/amitp/mapgen2) projects. The triangulation is a port of Mapbox's
[Delaunator](https://github.com/mapbox/delaunator).
