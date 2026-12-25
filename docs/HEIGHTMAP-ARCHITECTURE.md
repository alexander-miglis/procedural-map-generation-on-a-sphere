# Target architecture: heightmap + biome zones + material detail

The renderer currently evaluates 26 octaves of fractal noise *per march step, per pixel*, and the
terrain's diversity comes from archetype weights that modulate that noise's parameters. Everything
— geometry, diversity, fine detail — is one procedural height function sampled at the pixel rate.

The target inverts that:

| concern | today | target |
|---|---|---|
| geometry | 26 octaves per march step | sample a **heightmap** |
| diversity | archetype-blended noise parameters | **biome zones** |
| fine detail | more octaves of geometry | **bump + material maps** |

## Why this is the right shape, in terms of bugs already paid for

Every rendering defect this project has hit at close range comes from one root: *detail finer than
the renderer's sampling rate exists in the geometry*.

- **Stippled silhouettes and streaks down slopes** were the shading normal aliasing, because
  `lodFor` puts the finest octave near a two-pixel wavelength and the normal is a finite difference
  over 1.5 pixels. Mitigated by backing the normal off two octaves; *solved* by a heightmap that is
  band-limited by construction, with sub-texel detail in a mip-mapped normal map that the hardware
  filters for free.
- **The world-aligned grid** was GPU bilinear quantising sub-texel weights on a field with 10 km
  texels. A proper heightmap pyramid never asks a texel to span 10 km.
- **Marching cost**: a texture fetch replaces ~26 noise evaluations per step. This is the single
  largest performance lever left.

A procedural normal is a bump map without mip-maps. The whole point of moving detail into materials
is to get that filtering back.

## The one thing that does not survive contact

"It should all end up in a heightmap" cannot mean *one global heightmap*. At 6 faces x 4096 texels
a cube atlas still only reaches ~2.4 km per texel — coarser than the terrain we already draw. Metre
scale globally is ~10^14 texels. A fixed bake would trade the fractal zoom (a stated goal: "the
detail should increase the closer to the surface you come, kind of zooming into a fractal") for
flat ground past its resolution.

So the heightmap must be **generated on demand, per tile, at the LOD in view** — a clipmap/quadtree
pyramid, filled by the same noise that runs today, cached, and streamed as the camera moves. The
noise does not go away; it moves from *per-pixel-per-step* to *once per tile texel*, which is where
it stops being a sampling problem and starts being cheap.

Depth: pyramid down to roughly 1 m/texel. Below that, detail is material — which is exactly the
division being proposed, and it keeps the felt experience of zooming into a fractal because the
material detail keeps arriving after the geometry stops.

## Status

**Superseded in part by docs/PERMANENT-FIX.md**, which replaced step 2's "march against the
pyramid" with rasterising it: step 5's mesh path turned out to be the fix for the march's whole
artifact class, not an optional extra, so the raymarcher did not survive after all.

Where things stand:

- **Tile pyramid: done** (`src/PlanetGen.App/HeightPyramid.cs`), as a camera-centred clipmap:
  16 levels, 512 texels square, level 0 at 0.5 m spacing, one `R32F` array texture. The generator
  compiles the main shader's own preamble (`GlSurfaceRenderer.CommonGlsl`) and supplies only its own
  `main()`, so the cached height is by construction the identical function rather than a copy that
  could drift. Levels snap to twice their own texel spacing (which is also what makes the mesh
  rings crack-free) and regenerate only when the camera crosses a snap cell. Each level is worked out
  four levels finer than its own texels (`HeightPyramid.Finer`): band-limited to its texels, a cliff
  was wider and lower in every coarser ring, and moved up and down as the rings passed over it.
- **Mesh path: done, and it is the renderer** (`ClipmapMesh` + the two-pass draw in
  `GlSurfaceRenderer`): one solid grid at the finest useful level, hollow rings above it, morphing
  each ring into the next before the boundary. Sky and the analytic sea render in a fullscreen
  pass that writes logarithmic depth; the mesh composites against it.
- **Normals from the pyramid: done** -- texel-space central differences on the cached field, which
  retired the `lod - 2` shading fudge.
- **Biome zones (step 3) and material/bump detail (step 4): not started.** Archetypes still drive
  noise parameters at pyramid-generation time; detail below the mesh's vertex spacing is carried
  by the finest pyramid level's texels and there are no material or bump maps yet.

## Shape of the work

1. **Tile pyramid.** *(done -- see Status)* Quadtree over the cube-sphere. Each tile a heightmap texture generated from
   the existing anchored-octave noise at the tile's own frequency band — band-limited by
   construction, so a tile can never contain detail its texel spacing cannot represent. Cache and
   evict by distance. This subsumes the existing `TerrainAtlas` bake as the pyramid's coarse root.
2. **March against the pyramid.** Replace per-step `fbm()` with a heightmap sample at the LOD
   matching the ray's footprint. Keeps the current raymarcher; changes only what it samples.
   Expect a large speedup and the immediate disappearance of the sampling artifacts.
3. **Biome zones as the diversity axis.** Retire archetypes-as-noise-parameters. A biome ID +
   blend-weight map (already most of the way there: `FieldTexture` bakes moisture/temperature and
   `ArchetypeClassifier` already picks regions) selects material sets and per-biome height
   modifiers baked into the tile at generation time, not evaluated per pixel.
4. **Material + bump detail.** Per-biome albedo/normal/roughness, triplanar on the sphere, mip-
   mapped so fine detail filters instead of aliasing. This is where trees/grass/waves eventually
   hang off (Phase 4) and it is why the biome zones matter.
5. **Mesh path (optional, later).** Once tiles exist as heightmaps, generating vertex meshes from
   them is mechanical, and that is what unlocks collision and walking — the thing raymarching
   cannot give at all.

## What this costs

The fractal-zoom machinery (double-precision per-octave anchors) is *kept* — it moves into tile
generation. The archetype system is largely retired. The raymarcher survives; only its height
source changes. The riskiest step is 1, because tile generation, caching and eviction is real
systems work rather than a shader edit, and because seams between tiles at different LODs are the
classic place this architecture goes wrong.
