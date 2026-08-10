# Permanent fix: rasterise the pyramid as a mesh, stop raymarching it

> **Status: implemented.** The surface view is the clipmap mesh described below
> (`GlSurfaceRenderer` + `ClipmapMesh` + `HeightPyramid`); the march, its jitter, `lodFor`,
> `heightCached`, `pyramidElev`, the bisection and the view-ray shadow march are deleted. Normals
> come from the pyramid by texel-space finite difference, and the `lod - 2` fudge is gone. The
> testing changes at the bottom are in `tools/goldens.ps1` (120k regions, ground-to-orbit ladder,
> false-colour LOD goldens, a flown-in walk check) and `tools/pan-test.ps1` (120k regions).
> Step 2 (adaptive `FaceRes`) is intentionally not part of this change.

## The artifacts are one bug, not six

Distant terrain flattening into slabs. Stippled silhouettes. Streaks down slopes. Dither over the
planet from orbit. Terrain rolling like waves. Every one of them is the same thing: **a raymarcher
samples along the ray at discrete steps, and it cannot see anything finer than its step.**

The step is necessarily proportional to distance (a fixed number of pixels' worth), so the terrain
the march can resolve gets coarser with range, while the terrain the LOD *generates* is sized to the
pixel footprint. Those two disagree by a fixed factor, and everything falls out of that gap:

| symptom | the gap, concretely |
|---|---|
| flat distant terrain | at 50 km the step is ~1.2 km, but detail exists at ~155 m: the march literally cannot see the relief, so the silhouette is smooth while the shading normal still shows texture -- a painted slab |
| stipple on silhouettes | grazing rays bracket a thin ridge on one pixel and miss it on the next |
| streaks down slopes | the same, smeared along the view direction |
| orbital dither | step ~150 km against a ~9 km shell: the hit depth was decided purely by per-pixel jitter |
| waves while moving | LOD/level boundaries are functions of distance from the camera, so they sweep as you walk |

Each was patched individually. Each patch was correct as far as it went and none addressed the
cause, which is why they keep coming back wearing different clothes.

**The arithmetic that closes the argument.** To resolve 155 m detail at 50 km, the march needs ~75 m
steps over a ~100 km ray: ~1300 steps per pixel, against a budget of 220. Raymarching cannot have
both long view distance and fine geometry. No amount of step tuning fixes this; it is the algorithm.

## The fix

**Rasterise the height pyramid as a displaced vertex mesh, with a depth buffer, and delete the
march.** This is the classic geometry clipmap (Losasso & Hoppe), and the pyramid built in step 1 is
already exactly the input it needs.

A rasteriser has no step size. A vertex is evaluated *at* its position, exactly, at any distance.
Silhouettes are exact because they are triangle edges. The entire artifact class above cannot be
expressed:

- distant terrain keeps its relief, because vertices are exact at any range
- no stipple or streaks: nothing is being sampled along a ray
- no orbital dither: no jitter, because there is no march phase to decorrelate
- no sweeping boundaries: LOD rings morph (see below) instead of switching
- cost drops: rasterising ~1M triangles is far cheaper than 220 march steps x every pixel

And it unlocks what raymarching structurally cannot give at all: **collision and walking**, because
the terrain becomes actual geometry the CPU can query.

## Design

1. **Vertex rings from the existing pyramid.** Each clipmap level contributes a flat grid, drawn as
   a hollow ring (the inner square is covered by the finer level), so triangle count is roughly
   constant per level rather than growing with coverage. 14 levels x an n x n ring is a fixed budget.
2. **Displace in the vertex shader** by sampling the level's heightmap texture (vertex texture
   fetch). The heightmap is already generated, band-limited per level, and camera-snapped.
3. **Morph across level boundaries.** Each vertex blends its height toward the coarser level's value
   as it approaches the ring edge, so a vertex arrives at the boundary already agreeing with the
   level taking over. This is what permanently kills the popping/waves -- continuity is built into
   the geometry rather than patched in the sampler.
4. **Normals from the heightmap**, by finite difference in *texel* space (not screen space), which is
   band-limited by construction and removes the last reason for the current `lod - 2` fudge.
5. **Detail below vertex spacing goes to material and bump maps**, mip-mapped so the GPU filters
   them. This is the division already agreed: geometry down to what the mesh can carry, everything
   finer is material.
6. **Sky, water and atmosphere stay as they are.** The air-mass model, the exact spherical altitude
   and the analytic sea plane are all independent of how terrain gets on screen and are all correct.

## What gets deleted

The march loop, its jitter, its step-size heuristics, `lodFor`'s footprint rule, `heightCached`,
`pyramidElev`'s level-search and blending, the bisection, and the shadow march (shadows become a
shadow map or screen-space). That is most of the complexity and nearly all of the bug surface added
in this session.

`HeightPyramid` survives essentially unchanged -- it was the right thing to build, it was simply
feeding the wrong consumer.

## Order of work

1. **False-colour LOD debug view first.** Render each level as a distinct colour. This should have
   existed before the pyramid; it would have caught at least three of this session's bugs on sight,
   and it is the only way to see whether rings and morphing are behaving.
2. **Adaptive `FaceRes`.** At 120,000 regions the atlas gives ~6 texels per region, so the mesh being
   generated cannot be resolved by the field that carries it. `FaceRes` becomes a uniform rather
   than a shader const, scaled by region count.
3. **One ring, rasterised.** A single level, no morphing, drawn over the marched view. Verify it
   lands in the same place the march put it.
4. **All levels + morphing.** Verify by walking: the whole point is that nothing pops.
5. **Delete the march.**
6. **Normals + materials from the pyramid**, retiring `lod - 2`.

## Testing, which is where this session actually failed

Five of these bugs were found by the user, none by the test suite, because every check ran a single
static frame, at 8,000 regions, near the ground -- while the app is flown across the full altitude
range at 120,000 regions with a moving camera. Before the rewrite:

- goldens and pan tests run at **120,000 regions**, not 8,000
- vantages span **ground to orbit**, not just ground
- at least one check **moves the camera across frames** (the probe's walk mode), because a cache
  that follows the camera is invisible to any single-frame test
- the false-colour LOD view gets its own golden, so LOD structure changes are visible directly
  rather than inferred from artifacts
