# Third-party assets

## plants — scanned vegetation and stones

**Nothing draws these at present.** The trees, bushes and stones on the ground are grown in code and
wear the pictures of [`nature`](#nature). This set and its loader are what came before, and are kept
for whoever wants scanned plants back. Until then a build can do without them: `-p:FetchAssets=false`.

Trees, shrubs, ground cover and boulders from **Poly Haven** (<https://polyhaven.com>), all
**CC0 1.0** — public domain, no attribution required, commercial use fine.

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

## nature

Skins of everything that grows or lies loose: 26 pictures of 512×512, 2.6 MB together, in the repo.
The **shapes** are not files. Trees, bushes, tufts and stones are grown in code when the app starts
(`src/PlanetGen.Rendering/Nature`), and the distant ones are pictures the graphics card takes of them.

Made by `tools/prep-nature.py`, which downloads what it needs into `tools/.plant-cache/nature` (not in
the repo) and cuts single twigs, fronds and pieces of bark out of it. Source: Poly Haven.

**Licence: CC0 1.0** — public domain, no attribution required.

| Pictures | Source |
|---|---|
| `spruce`, `heath` | twigs of [`fir_tree_01`](https://polyhaven.com/a/fir_tree_01) |
| `oak` | [`shrub_01`](https://polyhaven.com/a/shrub_01) |
| `beech`, `birch`, `apple` | [`shrub_03`](https://polyhaven.com/a/shrub_03) |
| `willow` | [`shrub_02`](https://polyhaven.com/a/shrub_02) |
| `jungle` | [`island_tree_01`](https://polyhaven.com/a/island_tree_01) |
| `feather` (acacia) | [`jacaranda_tree`](https://polyhaven.com/a/jacaranda_tree) |
| `broadleaf` | [`pachira_aquatica_01`](https://polyhaven.com/a/pachira_aquatica_01) |
| `fern` | [`fern_02`](https://polyhaven.com/a/fern_02) |
| `herb` | [`weed_plant_02`](https://polyhaven.com/a/weed_plant_02) |
| `twig`, `bark_broad` | [`wild_rooibos_bush`](https://polyhaven.com/a/wild_rooibos_bush) |
| `bark_conifer`, `bark_pine` | [`fir_tree_01`](https://polyhaven.com/a/fir_tree_01), [`pine_tree_01`](https://polyhaven.com/a/pine_tree_01) |
| `bark_birch`, `bark_dead` | [`tree_small_02`](https://polyhaven.com/a/tree_small_02), [`dead_tree_trunk_02`](https://polyhaven.com/a/dead_tree_trunk_02) |
| `stone` | [`rock_boulder_dry`](https://polyhaven.com/a/rock_boulder_dry) |
| `grass`, `sedge`, `reed`, `cattail`, `palm`, `pine`, `cut` | drawn by the tool itself |

```
python tools/prep-nature.py               # rebuild the pictures
python tools/prep-nature.py sheet.png     # and lay them out side by side to look at
```

## rock — photographed rock surfaces

Eleven seamless surfaces: one per kind of bare rock, the turf that grows between them, and what lies on beaches.
From **Poly Haven**
(<https://polyhaven.com>), all **CC0 1.0** — public domain, no attribution required, commercial use
fine.

| Layer | Type | Scan | One tile covers |
| --- | --- | --- | --- |
| 0 | granite | [marble_cliff_05](https://polyhaven.com/a/marble_cliff_05) | 20.0 m |
| 1 | sandstone | [cliff_side](https://polyhaven.com/a/cliff_side) | 1.8 m |
| 2 | basalt | [dark_rock](https://polyhaven.com/a/dark_rock) | 2.4 m |
| 3 | limestone | [marble_cliff_06](https://polyhaven.com/a/marble_cliff_06) | 8.1 m |
| 4 | schist | [lichen_rock](https://polyhaven.com/a/lichen_rock) | 2.0 m |
| 5 | scree | [gray_rocks](https://polyhaven.com/a/gray_rocks) | 1.8 m |
| 6 | turf | [grass_ground](https://polyhaven.com/a/grass_ground) | 2.5 m |
| 7 | sand | [sand_03](https://polyhaven.com/a/sand_03) | 2.0 m |
| 8 | ripples | [aerial_beach_01](https://polyhaven.com/a/aerial_beach_01) | 30 m |
| 9 | pebbles | [ganges_river_pebbles](https://polyhaven.com/a/ganges_river_pebbles) | 2.2 m |
| 10 | shells | [shell_floor_01](https://polyhaven.com/a/shell_floor_01) | 3.0 m |

The types are named for what the surface looks like, not for what was photographed: the scans called
marble are of cliffs that pass for granite and limestone. Limestone is drawn from its own scan near the
eye only. Those blocks are too plain to be made a hundred metres wide, so a far wall takes the cracks of
the granite and keeps the colour of limestone.

Sand is prepared nearly without colour. The renderer gives it one from the rock behind the beach: coral white,
gold, orange, grey, or the black of a volcano's coast. The ripples were photographed from the air and are metres
long; they are drawn at a tenth of that, on dunes, on the dry part of a beach and on the shallow sea bed.

These *are* committed: 19 MB in all, and the app needs them on its first run.

### What the files hold

- `<type>_albedo.jpg` — colour, 1024×1024, in display space like every colour in the renderer. Half
  of the scan's ambient occlusion is multiplied in, because there is no separate map for it.
- `<type>_normal.jpg` — red and green are the tangent-space normal's x and y, blue is height, so one
  fetch gives both. z is `sqrt(1 - x² - y²)`. Height is 0.5 at the average surface.
- `manifest.json` — per type: `layer`, the `source` scan, `metres` of real rock across one tile,
  `heightMetres` from black to white in the height channel, `meanAlbedo` and `meanRoughness`.

Three things to know when sampling them:

- **y points up the image** (the OpenGL convention). Row 0 of the file is the top, so uploaded
  without a flip, v runs downwards and y points towards *smaller* v.
- **The beds of the sandstone and the schist lie along u.** Keep v on the world's vertical on a steep
  face, or the layers stand on end.
- `meanAlbedo` is measured on the shipped file. Dividing the texture by it leaves a pattern that
  averages to 1, to multiply onto a colour from elsewhere; it is also what to fade to where a tile
  gets smaller than a pixel.

`heightMetres` is worked out by comparing the scan's height and normal maps, since the library does
not publish it. Take it as good to about a quarter.

The terrain draws them through `src/PlanetGen.App/RockMaterial.cs`, which picks the drawn size from the
distance and not from `metres`: at its true two metres a tile would be a flat grey on any mountain. If
the files are missing the rock is drawn in plain colours.

### These are not shipped as downloaded

A scan is made to be looked at once. Repeated over a mountain, one bright corner becomes a
chequerboard and one dark bed becomes a stripe, so `tools/prep-rock.py` takes out whatever is broader
than about a quarter of a tile, in colour, relief and contrast alike, and any line that runs from edge
to edge; paints over the landmarks; and sets each rock to a brightness that fits its kind. To redo one:

```
python tools/prep-rock.py granite --preview=out
```

It needs Python with numpy and Pillow. `out` then holds every surface tiled 4×4, which is how to judge
it: look for the repeat, not at the rock. The rock types, their scans and their settings are the table
at the top of the script. The layer number is the order in that table, so append rather than reorder.

## nasa-moon

Lunar albedo map from NASA's **CGI Moon Kit** (<https://svs.gsfc.nasa.gov/4720>), downsampled to
1024×512.

**Licence: public domain** — NASA material is not subject to copyright. Credit:
"NASA's Scientific Visualization Studio".

## medieval

Surfaces for the procedural towns, bridges and ships in `src/PlanetGen.Rendering/Medieval`. The
buildings themselves are code; these are only what they are made of. One pair of 512×512 maps per
`KitMaterial`: `<material>_albedo.jpg` (display space) and `<material>_normal.jpg` (OpenGL convention,
green up). 4 MB, committed.

**Source: [Poly Haven](https://polyhaven.com). Licence: CC0** — no attribution required, credited
anyway. `rope` and `glass` are drawn by the script, because the library has no rope and no leaded
window. `manifest.json` names the scan behind every surface.

| field | meaning |
|---|---|
| `layer` | value of the material in the `KitMaterial` enum, so the layer in a texture array |
| `metres` | how much of a model one repeat covers; the models' UVs are in metres |
| `meanAlbedo` | average colour, for when the texture is not there or too far away to matter |
| `meanRoughness` | average of the scan's roughness map |

```
python tools/prep-medieval.py                 # everything
python tools/prep-medieval.py thatch slate    # only these
```

The scans are not used as downloaded. Each is evened out so that no stain or dark corner comes back
every two metres, and brought to a mean colour that suits old lime, weathered oak or worn stone. The
per-vertex tint multiplies that and decides what a particular house looks like. Row 0 of the images
is the top, and v on the models points up: flip the rows on upload, or sample with `-v`.

## people

The people one can stand in front of: eleven bodies on one skeleton, a face for everybody mixed from morphs,
hair and beards as cards, and a medieval wardrobe. `people.bin` holds the meshes, `manifest.json` names the
pictures. 10 MB, committed. Read by `src/PlanetGen.Rendering/Medieval/PersonAssets.cs`; without them the
crowd is drawn from the kit as before.

| what | from | licence |
|---|---|---|
| base mesh, skeleton, weights, morph targets | [MakeHuman](https://github.com/makehumancommunity/makehuman) `data/` | CC0 (the exported and the base data; the program is AGPL and nothing of it is used) |
| skins, eyes, brows, lashes, six heads of hair | MakeHuman [system assets](https://static.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html) pack | CC0 |
| wool, linen, leather, fleece, damask | [Poly Haven](https://polyhaven.com): poly_wool_herringbone, rough_linen, brown_leather, curly_teddy_natural, floral_jacquard | CC0 |
| all clothes, hats, helmets, beards, medieval haircuts, mail, quilting, straw, steel | `tools/prep-people.py`, `tools/people_wear.py`, `tools/people_cloth.py` | ours |

Of the community's hair packs nothing is used: several of their files say CC BY or AGPL in their own notes,
whatever the page of the pack says. Look into the `.mhclo` before taking one.

```
python tools/prep-people.py                   # everything, some ten minutes; fetches what it needs
python tools/prep-people.py wear hood         # one garment
python tools/prep-people.py look tunic.m+apron.m
python tools/prep-people.py pictures             # then: pack
```

It needs Python with numpy, scipy, Pillow, numba and meshoptimizer.
