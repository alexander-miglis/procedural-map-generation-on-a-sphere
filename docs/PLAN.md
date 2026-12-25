# Plan: from planet renderer to rich, living landscapes

> **Status: Phases 1 and 2 implemented and verified.**
>
> *Phase 1* — cube-sphere bakes (pole caps gone), 26-octave banded-persistence fractal zoom,
> right-drag tilt/roll plus WASD via `CameraController`, quality tiers, shader hot-reload at
> `shaders/surface.frag`, golden set in `tools/goldens.ps1`.
>
> *Phase 2* — hydraulic erosion (2.4) in `HydraulicErosion.cs`, run once per planet on a
> 256/face cube grid with neighbours resolved across face boundaries; archetypes (2.1/2.2) in
> `ArchetypeClassifier.cs` + the archetype atlas, blended in the shader as noise *parameters*;
> domain warping (2.3) driven by the derivative noise's own gradient.
>
> Deviations worth recording:
> - The SkSL fallback march dropped to 32 steps to pay for cube sampling inside its budget, and
>   archetypes are GL-only (they would not fit the SkSL program budget). Erosion reaches every
>   renderer regardless, because it lives in the baked field.
> - The two-phase march in 1.2 proved unnecessary — one full-LOD march fits the Ultra tier.
> - 2.2's per-archetype height *operators* were replaced by per-archetype *parameter blending*
>   (ridge, amplitude, terracing, anisotropy, warp) over a single fractal evaluation. Same visual
>   goal, flat cost, no branching.
> - Erosion runs at 256/face rather than the mesh resolution and seeds itself with noise first,
>   because eroding a smooth interpolated field produces nothing dendritic. Generation is now
>   ~2.9 s at 8k regions (was ~0.4 s) — within the plan's 2 s target only if erosion is excluded;
>   it is cached per planet, so it is paid once, not per render.
>
> Post-Phase-2 fix: the domain warp shipped sampling octave 0's anchor at 0.4x the frequency that
> anchor was baked at, which made the sampling coordinate camera-dependent and caused the landscape
> to wobble while walking (~300 m of terrain displacement per km travelled). It now samples a warp
> anchor baked at its own frequency. `tools/pan-test.ps1` was added to guard the invariant, since
> the golden set cannot: every golden is a single static camera.
>
> The globe and surface renderers are now one continuous descent: the wheel crosses the seam by
> itself in both directions, carrying scale, centre and orientation across (`EnterSurface` /
> `EnterGlobe` in `CameraController`, exercised by NavTest). There is no mode to enable. The surface
> camera reaches true nadir so it can reproduce the globe's straight-down view exactly, which
> required deriving screen-right from the heading rather than from `forward x position` — the cross
> product vanishes at nadir and its old fallback silently discarded the heading.
>
> **Seam removed by deleting one side of it.** The globe renderer is no longer the way you fly: the
> landscape renderer now covers two metres to orbit on its own, so there is no handover to be
> continuous across. Three changes made altitude possible:
> - The march modelled altitude as `alt0 + t*cv + t*t*curve`, the second-order Taylor expansion
>   about t=0. Exact near the ground, increasingly wrong with height — this, not shading, is why
>   the view degraded from a few tens of km up. Replaced with the exact `|E + t d| - 1`,
>   rationalised to avoid cancellation at the surface.
> - Empty space above the terrain is now skipped analytically (`sphereEntry`), so the march begins
>   at the planet no matter how far away the camera is. Cost *falls* with altitude: 0.4 ms at
>   30,000 km against 4.5 ms at 2 km. A ray that misses the shell is sky, which draws the limb.
> - Aerial perspective was `1 - exp(-hit*30)`, a uniform-density fog with no top, so any long ray
>   saturated to a flat wash. Now integrates real air mass through an exponential atmosphere
>   (closed form for linear altitude change), which reduces to the old behaviour near the ground
>   and to a thin shell from orbit. The sky fades to space with the air, so the planet has a limb.
>
> Globe/Equirectangular/Mollweide remain as map *exports*; they are no longer a separate way to fly.
>
> **Open polish at extreme range:** a visible dither/crosshatch over the planet from thousands of km
> (per-pixel march jitter at ~15 km footprints), and lighting at orbit is dim now that the sky
> bounce goes out with the atmosphere. The goldens have NOT been re-baselined — the default
> projection changed, so the CLI globe vantages now render as surface and must be re-specified
> rather than blindly re-blessed.
>
> **Superseded — was: known discontinuity at the seam:** the two renderers agree on geometry but not on
> shading, measured at mad 27 where they meet (55 km) and worse higher up, so the handover shows a
> visible change of appearance. The globe shades biome + hillshade through the SkSL path; the
> surface adds rock/snow/beach/river materials keyed on a slope that carries the 2.5x relief
> exaggeration, and Phase 2's archetypes are GL-only. Fixing it means unifying the material model
> across both shaders (or rendering both from the GL path, which needs `T_MAX` to scale with
> altitude). Deliberately *not* fixed by fading the surface's relief toward the globe's near the
> seam: that would make terrain change shape as the camera moves, which is the bug class
> `tools/pan-test.ps1` exists to prevent.
>
> **Phase 4 -- trees done.** `Scatter` -> `PropRenderer`: instanced low-poly MESHES from Kenney's
> Nature Kit (CC0, vendored in `assets/kenney-nature`, loaded by `PropModels`' small OBJ/MTL
> reader -- these files use only positions, normals, faces and flat Kd colours). Billboards were
> tried first and discarded: no silhouette from above, no trunk/canopy parallax, and they swivel
> as you walk past. The CPU scatter decides where and what; the vertex shader reads the height
> pyramid for how high, so a trunk sits on the drawn ground by construction rather than by CPU/GPU
> agreement. Models share one vertex buffer and draw one instanced call per model. Hashed-dissolve
> cutout rather than blending, so foliage writes depth and never needs sorting; faded by distance
> AND by eye height (props are a near-camera feature; from altitude the draw radius is just a disc
> of trees). Rebuilt off-thread on cell crossings, first build blocking so the world is never
> briefly bare. Goldens: `props-forest`, `props-savanna`.
> **Remaining in Phase 4: clouds and grass.**
>
> **Phase 4's waves shipped early** (ahead of Phase 3, because the shoreline work demanded them):
> Gerstner ocean with wave groups, shoaling, refraction, whitecaps, breakers, a persistent foam
> field, shore wash and wet sand -- `SeaState`, `OceanWaveSystem`, `OceanFoamField`, `OceanGlsl`.
> Also from Phase 4: a day/night clock driving a world-space sun, moons that light the night, and
> an atmosphere shell seen from orbit.
>
> **Phase 3 status -- three of four parts done:**
> - *3.1 BiomeSpec* -- done (`BiomeSpec.cs`): densities, species, archetype affinities and shore
>   wave energy, with `Biomes.Classify` still the single classifier.
> - *3.2 CPU parity API* -- done (`SurfaceQuery.cs`), and **parity is met**: worst disagreement
>   with GPU-generated heights across five vantages is 0.00017 field units, ~3.8 rendered metres,
>   which is float rounding order rather than a difference in the model. Verified by capping the
>   generator's octaves (probe value 19) and comparing the two sides octave by octave.
>
>   The bug that comparison found is worth remembering: a swizzle in the hash, `dot(p, p.yxz)`
>   ported with the wrong two terms. It produced perfectly plausible noise -- just a *different*
>   field from the one the GPU draws -- so nothing looked broken; only the octave-by-octave diff
>   pinned it to octave zero. Ported noise needs numeric comparison, not visual inspection.
> - *3.3 Prop scatter* -- done (`Scatter.cs`): deterministic from seed+cell, biome-driven density,
>   slope and elevation filtered. Verified identical across instances, nothing below water,
>   species following the table. The debug overlay is not drawn yet.
> - *3.4 Shore distance field* -- done (`ShoreDistance.cs`, jump flooding across cube faces with
>   neighbours resolved through the sphere), verified against brute force to 0.1%, baked to a cube
>   atlas with a square-root encoding.
>
>   Worth recording, because it changed the design: the baked field measures distance to the
>   *region-level* coastline, and that is **not** the coastline the renderer draws. The visible
>   shore is where the base field plus 26 octaves of detail crosses sea level, which measured
>   57 km from the nearest baked coast at one test beach. So the shore field is data for biomes and
>   broad wave energy; the surf has to keep reading the pyramid, which is the surface it breaks on.

> **December 2026: the planet is inhabited, and parts of this plan are overtaken.** The README
> describes what is there now; in short:
> - The scatter of 3.3 (`Scatter.cs`, `PropRenderer.cs`), its scanned plants and the table of 3.1
>   (`BiomeSpec.cs`), which only the scatter read, are gone. What grows is grown in code and sown by
>   `Nature/Wilderness.cs`; the density of woodland is one formula, `Woodland.cs`, that the ground
>   shader shares, so that a wood seen from far off is where its trees are.
> - Phase 4's weather, seasons and precipitation are done (`WeatherMap.cs`, `WeatherGlsl.cs`),
>   and rivers, lakes and canals are surfaces of their own.
> - Not in this plan at all: settlements, roads, trade, armies, caves and ruins. They live in
>   `PlanetGen.Core/Civilization`, `Landscape` and `Society`, and all of it can be asked for any
>   place and any hour without having run what came before.
> - The height function has new terms (escarpments, mesas, sea cliffs, stacks). The C# side in
>   `SurfaceQuery.cs` has them too, and the parity check of 3.2 is still how to find out whether the
>   two agree.

Goal: dramatic, diverse landscapes with continuously increasing detail down to ground level
("zooming into a fractal"), on a foundation that later carries trees, waves, grass and weather —
which is why biome zones become first-class data, not just colours.

Everything below builds on what exists and is verified today:

- Deterministic planet pipeline: plates → elevation → climate → rivers → biomes (`PlanetGen.Core`)
- Baked field/river textures + biome LUT (`FieldTexture`, `TerrainAtlas`)
- Double-precision octave anchors enabling metre-scale noise on a planet (`ContinuousTerrain.ComputeAnchors`)
- Raw-GL raymarched surface view: erosion fBm, soft shadows, materials, haze (`GlSurfaceRenderer`)
- Probe harness with camera parameters and screenshot capture for verification

---

## Phase 1 — Foundation fixes (unblocks everything else)

### 1.1 Cube-sphere bakes — removes the polar caps

**Problem.** The equirectangular bake cannot represent the poles: `FieldTexture.BakeFields` skips
triangles that encircle a pole (they span > π of longitude), and `FillPolarRows` then smears the
last covered row poleward. The result is the flat "round cap" disc at each pole. Equirectangular
also wastes resolution at high latitudes and is the reason the shader needs seam handling.

**Fix.** Replace the equirect textures with a **cube-sphere atlas**: six faces, gnomonic
projection, laid out in a 3×2 texture atlas.

- Bake: for each face, transform Delaunay triangles into face coordinates and `DrawVertices`
  as today. No triangle spans a face discontinuity if triangles are assigned to every face they
  touch (a triangle is drawn on up to 3 faces; clipping not required, just overdraw past the face
  edge into a gutter border).
- Gutters: bake each face with an N-texel border sampled from the neighbouring faces so manual
  bilinear never reads across a face seam.
- Shader sampling: `faceOf(p)` = dominant axis; `uv = 0.5 + 0.5 * (minor axes / major axis)`;
  one function replaces `uvOf`, used by fields, rivers and all future data textures.
- Rivers: bake polylines per face in face coordinates (same unwrapping logic, simpler because
  faces have no wraparound).

**Touches.** `FieldTexture` (new `BakeCubeFields`/`BakeCubeRivers`), `TerrainAtlas`,
`GlSurfaceRenderer` + both SkSL shaders (sampling helper), `ContinuousTerrain` globe shader.

**Acceptance.** Globe render at the pole shows terrain, not a disc; surface view standing at
lat 89.9° looks like anywhere else; bake gap check (the old "unwritten pixels" probe) reports 0;
pan-consistency cross-correlation still passes.

**Risk.** Face-edge continuity of manual bilinear — mitigated by gutters; verified by rendering a
camera path across an edge and cross-correlating.

### 1.2 True fractal zoom — detail that keeps arriving

**Problem.** Detail stops arriving below ~2 m wavelength: `MaxOctaves = 22`, `TERRAIN_OCT = 16`,
and constant 0.5 persistence means octave 20 contributes ~0.1 mm — invisible. Zooming "into the
fractal" requires the spectrum to continue.

**Fix.**
- Raise `MaxOctaves` to 26 (anchors are cheap: 26×6 floats) → wavelengths to ~10 cm.
- **Banded persistence** instead of flat 0.5: macro octaves (0–6) 0.50, meso (7–14) 0.55,
  micro (15+) 0.68. Real ground roughness has more energy at fine scales than a 0.5-persistence
  fBm; this is what makes close ground look like ground instead of rubber.
- Keep LOD-by-footprint exactly as is (it already gates octaves per sample); raise the cap only.
- Last 2–3 active octaves evaluated for **normals only** (shading), not geometry — halves the
  cost of the finest detail with no visible geometry loss at those scales.
- Two-phase march for cost: bracket the hit against a 6-octave surface (cheap, long rays), then
  re-march the short bracketed interval against the full-LOD surface. Unlike the SkSL-era split,
  the *final* surface is the true one — the coarse pass only chooses where to look closely.

**Touches.** `ContinuousTerrain.ComputeAnchors` (count + per-octave amplitude table uniform),
`GlSurfaceRenderer` shader, quality-tier constants.

**Acceptance.** Screenshot ladder at eye heights 5000 m → 2 m shows new structure appearing at
every level; frame time at 1440p within tier budget; pan test at 2 m eye height translates rigidly.

### 1.3 Input: right-mouse tilt + camera polish

- **Surface view:** RMB-drag = tilt — vertical motion changes pitch, horizontal changes camera
  roll (roll needs a `SurfaceRollDegrees` option and a roll rotation of `camRight/camUp`).
  LMB-drag stays look (heading + pitch); wheel stays eye height.
- **Globe view:** RMB-drag vertical = tilt towards the horizon — implemented as a blend that
  lowers the orthographic camera towards a perspective at-angle view (start simple: map RMB-Y to
  `CameraRoll`, already an option, and add perspective tilt in Phase 5 if wanted).
- Input map goes through one small `CameraController` class instead of inline handlers in
  `MainForm` (they are already ~80 lines and about to grow): tracks buttons, drag anchors, and
  writes to `RenderOptions`; unit-testable without a window.
- Continuous repaint mode in surface view (WinForms timer at ~60 Hz + `time` uniform) — needed
  by waves/clouds later, useful now for smooth input.

**Acceptance.** Manual: both buttons behave as specified; probe gets `roll` parameter; no
regression in globe drag.

### 1.4 Iteration infrastructure (cheap, pays for itself immediately)

- **Shader hot-reload:** `GlSurfaceRenderer` loads GLSL from `shaders/surface.frag` when present
  (dev), falling back to the embedded string (shipping). Look iteration stops requiring rebuilds.
- **Quality tiers:** Fast / Balanced / Ultra presets over march steps, octave caps, shadow steps.
- **Golden-image harness:** promote the ad-hoc probe screenshots into a scripted set of ~10
  canonical vantages rendered per change and diffed (the `imgdiff`/`Shift` tools already exist);
  catches regressions like the filtering grid automatically next time.

---

## Phase 2 — Landscape diversity

The single "highland roughness" scalar is why everything currently looks like variations of one
material. Diversity = **terrain archetypes** driven by the planet's own data.

### 2.1 Archetype assignment (CPU bake)

Classify every region into archetype *weights* (not hard IDs) from data the planet already has:

| Archetype | Assigned from |
|---|---|
| Alpine ridges | high elevation + plate compression + young boundary distance |
| Old rounded hills | moderate elevation + far from boundaries |
| Plateau / mesa | high flat elevation + dry |
| Dune sea | hot + very dry + low relief (wind direction available per region) |
| Badlands | dry + moderate slope + soft-rock noise |
| Glacial | cold + high (U-valleys along baked rivers) |
| Volcanic field | rift boundaries (negative compression) + hotspot noise |
| Karst / hoodoo | wet + carbonate noise mask |

Bake weights into two RGBA cube-atlas textures (8 channels), bilinear-blended in shader → smooth
transitions between landscape types. Plus a channel for **wind direction** (dune orientation) and
one reserved for erosion flow (2.4).

### 2.2 Archetype height operators (GLSL)

Each archetype contributes through its own operator on the shared anchored-octave machinery:

- Alpine: current ridged + erosion damping, higher amplitude.
- Hills: billow (|n| inverted), high persistence, low amplitude.
- Mesa: height quantisation with smoothstep cliffs + hard strata banding in albedo.
- Dunes: anisotropic noise — coordinates stretched along baked wind direction, crest sharpening.
- Badlands: fine ridged + strong strata colours.
- Glacial: widen/deepen the river-valley carve into U-profiles, smooth floors.
- Volcanic: Worley-based cones (a second cellular noise primitive, same anchor scheme).
- Karst: inverted Worley spikes, sparse.

Blend: `height = Σ wᵢ · opᵢ(sd)` with the archetype weights; operators share octave anchors so
cost stays bounded (evaluate only operators with weight > ε — typically ≤ 2 per pixel).

### 2.3 Domain warping

One low-frequency warp field `warp = fbm₃(sd)` distorting the input of all operators
(iq's technique). This is the single cheapest "nature is not lattice-shaped" multiplier and
benefits every archetype at once. Warp strength itself varies by archetype.

### 2.4 Hydraulic erosion bake (the big rock-mover)

Stream-power erosion run once per planet on the cube-face height grids (CPU, ~1–3 s at 6×1024²):
carves **dendritic valley networks** into the *baked* base field, which no noise can fake.
Every renderer (globe, surface, future mesh engine) inherits it through the bake. Deposits a
flow-accumulation channel reused for: valley albedo, sediment material, and future river/waterfall
placement. This replaces guesswork "valley carve" with actual drainage-consistent terrain.

**Acceptance for Phase 2.** A single flight (scripted probe path) crossing desert → badlands →
alpine → glacial shows visibly distinct landscape *forms*, not just colours; golden images per
archetype; generation time still < 2 s at 8k regions (erosion amortised per planet).

---

## Phase 3 — Biomes as data (the trees-and-waves foundation)

### 3.1 BiomeSpec table

Promote `Biome` from an enum+colour to a data-driven spec (JSON-serialisable next to presets):

```
BiomeSpec {
  id, name, baseColor,
  archetypeAffinities[],      // feeds 2.1
  groundRoughness, albedoNoise,
  treeDensity, treeSpecies[], // for Phase 4
  grassDensity, rockDensity,
  shoreWaveEnergy             // for waves
}
```

`Biomes.Classify` remains the single classifier (CPU and the LUT bake both call it — they already
do), so gameplay queries and rendering can never disagree.

### 3.2 Biome ID + parameter textures

- Bake a biome **ID** map (cube atlas, nearest-sampled — IDs must not interpolate) plus a
  parameter map (densities etc., bilinear).
- Shader consumes parameters, not IDs, for continuous blending; tools/queries consume IDs.
- CPU query API: `planet.SampleSurface(lat, lon)` → elevation (base + CPU-evaluated octaves —
  the anchored noise is trivially portable to C#), biome ID, archetype weights. This is the
  API trees, gameplay and the future collision engine all share. Verified against the GPU by
  rendering a probe grid and comparing (parity test).

### 3.3 Deterministic prop scatter (data layer only, no rendering yet)

- World-space scatter lattice: for any surface cell (anchored-lattice cell id at a chosen
  octave), a hash yields prop instances: position jitter, species from `BiomeSpec.treeSpecies`,
  size, rotation. Same seed → same forest, independent of camera.
- API: `Scatter.Query(cellId) → PropInstance[]`, biome-density-driven, elevation/slope-filtered
  (no trees on cliffs/above treeline — uses 3.2 queries).
- Deliverable this phase: the query + a debug overlay (dots on the surface view) proving
  distribution, density and determinism.

### 3.4 Shore distance field

Bake signed distance-to-coast (from the elevation sign on cube faces, jump-flood algorithm).
Needed by waves, beaches, foam, and shallow-water colour. Cheap, reusable.

---

## Phase 4 — Life and motion (uses everything above)

- **Waves:** water shading with Gerstner-style normal perturbation driven by `time`, amplitude
  from `shoreWaveEnergy` × shore-distance falloff; foam band from 3.4. No geometry.
- **Trees:** impostor/billboard instancing in the GL renderer fed by 3.3 (frustum-limited cell
  walk around the camera; instanced quads with species atlas; fade by distance). This is the
  first *object* renderer — kept separate from the terrain pass.
- **Clouds + time-of-day:** sun position from a time-of-day option (uniform already exists);
  2D cloud-shadow noise layer first (cheap, huge realism), volumetric later if wanted.
- **Grass:** screen-space blades near camera (same scatter machinery, finer octave cell).

Each is an isolated shader/renderer addition; none touches generation.

---

## Phase 5 — Walkable planet (the mesh engine, when it's time)

The references' architecture (cube-sphere quadtree), now justified because gameplay needs
collision:

- Quadtree per cube face (matches the Phase-1 atlas layout 1:1); leaf = 33×33 vertex patch
  evaluated by the **same** height function via the CPU parity API (3.2); skirts for cracks;
  floating-origin camera-relative vertices (the anchor scheme already solves the hard part).
- Raymarcher remains for far terrain/sky; near patches render as meshes (hybrid, like most
  planet engines).
- Collision = the same patch evaluation; character controller on top.

This phase is deliberately last: everything before it (height function, biomes, scatter,
erosion) transfers unchanged.

---

## Cross-cutting: performance & verification budgets

| View | Target (RX 9070 XT) |
|---|---|
| Globe 4K | ≤ 30 ms |
| Surface 1440p Balanced | ≤ 20 ms |
| Surface 1440p Ultra | ≤ 50 ms |
| Generation 8k regions | ≤ 2 s including erosion bake |

Per-phase verification: golden-image set, pan/zoom rigid-translation cross-correlation,
bake-coverage checks, CPU/GPU height parity (3.2), determinism (same seed twice → identical
renders).

## Suggested order of execution

1.1 cube bakes → 1.3 input (small, user-visible) → 1.4 hot-reload/tiers → 1.2 fractal zoom →
2.4 erosion → 2.1–2.3 archetypes+warp → 3.1–3.4 biome data → 4 waves → 4 trees → 4 clouds → 5.

Rationale: cube bakes first because archetype/biome/shore textures all want the new atlas format;
erosion before archetypes because eroded base terrain changes how much archetype work is needed;
biome data before any props because trees/waves read it.
