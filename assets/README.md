# Third-party assets

## plants — scanned vegetation and stones

Every scattered prop: trees, shrubs, ground cover and boulders. From **Poly Haven**
(<https://polyhaven.com>), all **CC0 1.0** — public domain, no attribution required, commercial
use fine. The low-poly stand-in set they replaced has been removed.

Loaded by `GltfModel` and shaded from each material's own maps: base colour (alpha = leaf
coverage), tangent-space normal, and the packed occlusion/roughness/metalness map. A tree is
several materials — bark, branches, leaves — and each is drawn with its own textures over the same
instances.

### These are not in git

61 MB of binary meshes and textures don't belong in history, so the prepared set is published as a
release asset and fetched on demand:

```
tools/fetch-assets.ps1        # populates assets/plants
```

Building `PlanetGen.App` runs this automatically when `assets/plants` is absent (`-p:FetchAssets=false`
to skip). It is never fatal — with no prop set the scatter draws nothing and everything else renders
normally.

`assets/nasa-moon` *is* committed: 868 KB, and re-deriving it means fetching a multi-GB NASA TIFF and
resampling.

### These are not shipped as downloaded

The scans are film geometry with no low LOD rungs. `pine_tree_01`'s largest mesh is 6.95 million
triangles; `island_tree_02` is 1.07 million. Against a renderer drawing thousands of instances
inside 900 m, none of that is usable, so `tools/prep-plant.py` reduces each asset offline and
writes the small result here. `tools/plants.txt` lists the set and the triangle budget each was
reduced to. To re-prepare one:

```
python tools/prep-plant.py island_tree_02 --budget=40000
```

The tool does four things the raw download does not:

- **Reduces the geometry**, differently per material. Solid parts (trunk, branches) are vertex
  clustered. Alpha parts are *never* clustered — the leaves are an atlas, eight leaves on a black
  field, and averaging UVs drags them into the background — so each leaf card is collapsed to a
  quad on its four corner vertices, keeping real positions and real atlas UVs, and the survivors
  are grown to hold the canopy's density when cards have to be dropped.
- **Merges the opacity map into the base colour's alpha.** Poly Haven's glTF export omits it and
  ships base colour as JPG, a format with no alpha channel, while the library holds coverage in a
  separate `*_alpha` map. Without this every leaf renders as its full rectangle, background and all.
- **Bakes `KHR_texture_transform` into the UVs**, which the app's reader has no notion of.
  `island_tree_02` tiles its bark 15×.
- **Rebuilds foliage normals** as outward rays from the canopy centre. Clustering averages leaf
  normals that point every way, and they cancel; a canopy is a soft mass anyway.

### Adding one

Add a line to `tools/plants.txt`, run the tool, and map a species to it in
`PropModels.SpeciesAsset`. Every **mesh** in the file becomes a separate model and the scatter
picks between them per instance, so a file's natural variations become variety on the ground.

### Quixel Megascans / Megaplants

The same loader takes these, and they need no `prep-plant.py` pass because they ship LOD0–LOD7
already — export **glTF at LOD 3–6** with 2K textures straight into `assets/plants/`. They can't be
vendored here because Fab downloads require an Epic account. Check the licence tier per asset:
Megascans stopped being free for all engines after 2024, though the Fab EULA does permit
non-Unreal use, unlike the old Epic Content License.

## nasa-moon

Lunar albedo map from NASA's **CGI Moon Kit** (<https://svs.gsfc.nasa.gov/4720>), downsampled to
1024×512.

**Licence: public domain** — NASA material is not subject to copyright. Credit:
"NASA's Scientific Visualization Studio".
