"""
Fetches a Poly Haven plant and reduces it to something a planet can scatter thousands of.

Why this exists: the scans are film geometry. pine_tree_01's largest mesh is 6.95 million triangles
and fir_tree_01's is 4.18 million, against a renderer that draws thousands of instances inside a
900 m radius. Nothing about the runtime can absorb that, and the library ships no low LOD rungs
(which is precisely what packs like Quixel's Megaplants sell). So the reduction happens once, here,
offline, and the app loads the small result.

Foliage is not reduced the way a solid mesh is. A tree arrives split by material into a solid part
(trunk, bark, branches) and alpha-cut parts (leaves, twigs), and those want opposite treatments:

  solid   vertex clustering -- snap vertices to a grid, average each cell, drop the triangles that
          collapse. Cheap, robust, and it holds a trunk's silhouette well at high ratios.

  leaves  DO NOT cluster. A leaf card is four vertices spanning a whole leaf; averaging across cards
          welds neighbouring leaves into folded sheets and punches holes through the canopy. Instead
          whole cards are dropped and the survivors grown about their own centres, which keeps the
          canopy's density and its silhouette while removing most of its triangles. This is what the
          card-based foliage LOD in production engines does.

Usage:  python tools/prep-plant.py <asset> [--budget 12000] [--res 1k]
"""

import json
import struct
import sys
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image
from PIL import Image

API = "https://api.polyhaven.com/files/"

# Poly Haven rejects urllib's default agent with a 403.
_opener = urllib.request.build_opener()
_opener.addheaders = [("User-Agent", "planetgen-prep-plant/1.0")]
urllib.request.install_opener(_opener)
ROOT = Path(__file__).resolve().parent.parent
OUT_ROOT = ROOT / "assets" / "plants"

# Component types, glTF's numbering.
FLOAT, USHORT, UINT = 5126, 5123, 5125


def fetch(asset: str, res: str, cache: Path) -> tuple[dict, bytes, dict]:
    """Downloads the glTF, its buffer and its textures, caching them outside the repo."""
    cache.mkdir(parents=True, exist_ok=True)
    files = json.loads(urllib.request.urlopen(API + asset).read())["gltf"][res]["gltf"]

    gltf_path = cache / f"{asset}.gltf"
    if not gltf_path.exists():
        urllib.request.urlretrieve(files["url"], gltf_path)
    gltf = json.loads(gltf_path.read_text())

    textures = {}
    for name, entry in files["include"].items():
        target = cache / name
        target.parent.mkdir(parents=True, exist_ok=True)
        if not target.exists():
            print(f"    fetching {name} ({entry['size'] / 1e6:.1f} MB)")
            urllib.request.urlretrieve(entry["url"], target)
        if not name.endswith(".bin"):
            textures[name] = target

    buffer = (cache / gltf["buffers"][0]["uri"]).read_bytes()
    return gltf, buffer, textures


def composite_alpha(asset: str, res: str, diffuse: Path, out: Path, listing: dict) -> bool:
    """
    Merges the separate opacity map into the base colour's alpha channel.

    Poly Haven's glTF export drops it. The leaf base colour ships as a JPG -- a format with no alpha
    channel at all -- while the library holds the coverage in its own `*_alpha` map that the glTF
    never references. Without it the cut-out has nothing to test and every leaf card renders as its
    full rectangle, atlas background included, which is why the canopy came out as black confetti.
    """
    # "island_tree_02_leaves_diff_1k.jpg" -> the listing's "leaves_alpha" entry.
    stem = diffuse.name
    for suffix in (f"_diff_{res}", f"_Diffuse_{res}"):
        if suffix in stem:
            prefix = stem.split(suffix)[0].replace(f"{asset}_", "").replace(asset, "")
            break
    else:
        return False

    key = f"{prefix}_alpha" if prefix else "alpha"
    entry = listing.get(key) or listing.get(key.capitalize())
    if not entry:
        return False

    url = entry.get(res, {}).get("jpg") or entry.get(res, {}).get("png")
    if not url:
        return False

    alpha_file = out.parent / f".{key}.tmp"
    urllib.request.urlretrieve(url["url"], alpha_file)
    colour = Image.open(diffuse).convert("RGB")
    mask = Image.open(alpha_file).convert("L").resize(colour.size)
    colour.putalpha(mask)
    colour.save(out, "PNG")
    alpha_file.unlink(missing_ok=True)
    return True


def composite_alpha(asset: str, res: str, diffuse: Path, out: Path, listing: dict) -> bool:
    """
    Merges the separate opacity map into the base colour's alpha channel.

    Poly Haven's glTF export drops it. The leaf base colour ships as a JPG -- a format with no alpha
    channel at all -- while the library holds the coverage in its own `*_alpha` map that the glTF
    never references. Without it the cut-out has nothing to test and every leaf card renders as its
    full rectangle, atlas background included, which is why the canopy came out as black confetti.
    """
    stem = diffuse.name
    for suffix in (f"_diff_{res}", f"_Diffuse_{res}"):
        if suffix in stem:
            prefix = stem.split(suffix)[0].replace(f"{asset}_", "").replace(asset, "")
            break
    else:
        return False

    key = f"{prefix}_alpha" if prefix else "alpha"
    entry = listing.get(key) or listing.get(key.capitalize())
    if not entry:
        return False
    url = entry.get(res, {}).get("jpg") or entry.get(res, {}).get("png")
    if not url:
        return False

    alpha_file = out.parent / f".{key}.tmp"
    urllib.request.urlretrieve(url["url"], alpha_file)
    colour = Image.open(diffuse).convert("RGB")
    mask = Image.open(alpha_file).convert("L").resize(colour.size)
    colour.putalpha(mask)
    colour.save(out, "PNG")
    alpha_file.unlink(missing_ok=True)
    return True


def accessor(gltf: dict, buffer: bytes, index: int) -> np.ndarray:
    """Reads an accessor, honouring the bufferView's stride."""
    acc = gltf["accessors"][index]
    view = gltf["bufferViews"][acc["bufferView"]]
    count = acc["count"]
    components = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[acc["type"]]
    dtype = {FLOAT: np.float32, USHORT: np.uint16, UINT: np.uint32}[acc["componentType"]]

    start = view.get("byteOffset", 0) + acc.get("byteOffset", 0)
    stride = view.get("byteStride") or components * np.dtype(dtype).itemsize
    if stride == components * np.dtype(dtype).itemsize:
        flat = np.frombuffer(buffer, dtype=dtype, count=count * components, offset=start)
    else:
        raw = np.frombuffer(buffer, dtype=np.uint8, count=count * stride, offset=start)
        raw = raw.reshape(count, stride)[:, : components * np.dtype(dtype).itemsize]
        flat = np.ascontiguousarray(raw).view(dtype).reshape(-1)
    return flat.reshape(count, components).astype(np.float32 if dtype == np.float32 else np.uint32)


def cluster(pos, nrm, uv, tris, budget):
    """Vertex clustering to roughly `budget` triangles. Solid geometry only."""
    if len(tris) <= budget:
        return pos, nrm, uv, tris

    lo, hi = pos.min(axis=0), pos.max(axis=0)
    extent = np.maximum(hi - lo, 1e-6)
    # Triangle count falls off roughly with the square of the grid step, so aim the grid at the
    # ratio rather than iterating: a few percent either side of the budget does not matter.
    grid = max(4, int(round(48 * (budget / len(tris)) ** 0.5 * 4)))

    cell = np.floor((pos - lo) / extent * grid).astype(np.int64)
    cell = np.clip(cell, 0, grid - 1)
    key = (cell[:, 0] * grid + cell[:, 1]) * grid + cell[:, 2]

    order, inverse = np.unique(key, return_inverse=True)
    n = len(order)
    counts = np.bincount(inverse, minlength=n).reshape(-1, 1)

    def average(values):
        out = np.zeros((n, values.shape[1]), dtype=np.float64)
        np.add.at(out, inverse, values)
        return (out / counts).astype(np.float32)

    new_tris = inverse[tris]
    keep = (new_tris[:, 0] != new_tris[:, 1]) & (new_tris[:, 1] != new_tris[:, 2]) \
        & (new_tris[:, 0] != new_tris[:, 2])
    return average(pos), average(nrm), average(uv), new_tris[keep]


def thin_cards(pos, nrm, uv, tris, budget, seed):
    """
    Drops whole leaf cards and grows the survivors. Cards are the connected components of the
    triangle graph; a canopy is tens of thousands of them, each a handful of triangles.
    """
    if len(tris) <= budget:
        return pos, nrm, uv, tris

    # Union-find over vertices joined by a triangle: each card is one component.
    parent = np.arange(len(pos), dtype=np.int64)

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for a, b, c in tris:
        ra, rb, rc = find(a), find(b), find(c)
        if ra != rb:
            parent[rb] = ra
        if ra != rc:
            parent[rc] = ra

    roots = np.array([find(t) for t in tris[:, 0]])
    cards, card_of_tri = np.unique(roots, return_inverse=True)

    rng = np.random.default_rng(seed)
    fraction = min(1.0, budget / len(tris))
    chosen = rng.random(len(cards)) < fraction
    if not chosen.any():
        chosen[rng.integers(0, len(cards))] = True

    keep = chosen[card_of_tri]
    tris = tris[keep]

    # Grow the survivors about their own centres so the canopy keeps its density. Area scales with
    # the square of the linear factor, hence the square root of the inverse keep fraction, damped
    # because leaves that grow too far outrun the branch they hang from.
    grow = min(1.9, (1.0 / max(fraction, 1e-3)) ** 0.5 * 0.55 + 0.45)
    pos = pos.copy()
    used = np.unique(tris)
    owner = np.array([find(v) for v in used])
    for card in np.unique(owner):
        members = used[owner == card]
        centre = pos[members].mean(axis=0)
        pos[members] = centre + (pos[members] - centre) * grow
    return pos, nrm, uv, tris


def components(pos, tris):
    """Connected components of the triangle graph. One leaf card is one component."""
    parent = np.arange(len(pos), dtype=np.int64)

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for a, b, c in tris:
        ra, rb, rc = find(a), find(b), find(c)
        if ra != rb:
            parent[rb] = ra
        if ra != rc:
            parent[rc] = ra
    roots = np.array([find(v) for v in range(len(pos))])
    return roots


def quadify_cards(pos, nrm, uv, tris, budget, seed):
    """
    Collapses every leaf card to a single quad, keeping its four corner vertices.

    This is the reduction alpha foliage actually wants. The leaves are mapped to an ATLAS -- eight
    leaves on a black field -- so averaging UVs, which is what vertex clustering does, drags them
    into the black background and the canopy renders as a dark mass. Whole-card dropping preserves
    the UVs but Poly Haven subdivides its cards, so cutting to a triangle budget by dropping meant
    binning 99% of the leaves and the canopy became specks.

    Taking the four extreme vertices OF THE CARD keeps real positions and real atlas UVs, turns a
    hundred triangles into two, and leaves the leaf looking like itself. Only after that, if the
    budget still demands it, are whole cards dropped.
    """
    # Already cheap enough: leave it exactly as the artist built it. A fern is 7k triangles to
    # begin with and needs no reduction at all.
    if len(tris) <= budget:
        return pos, nrm, uv, tris

    pos = pos.copy()
    roots = components(pos, tris)
    order = np.argsort(roots, kind="stable")
    grouped = roots[order]
    starts = np.flatnonzero(np.r_[True, grouped[1:] != grouped[:-1]])
    groups = np.split(order, starts[1:])

    # Card-based foliage is thousands of separate quads. A plant modelled as ONE connected surface
    # -- a fern's fronds, a tuft of grass -- is not, and collapsing its single component to a quad
    # deletes the plant (a fern came out as 26 triangles). Fall back to clustering there: its UVs
    # are a coherent unwrap rather than an atlas, so averaging them is survivable.
    if len(groups) < 16:
        return cluster(pos, nrm, uv, tris, budget)

    rng = np.random.default_rng(seed)
    keep_fraction = min(1.0, budget / max(2 * len(groups), 1))
    chosen = rng.random(len(groups)) < keep_fraction

    # Growing the survivors keeps the canopy's density when cards have been dropped. Coverage goes
    # with the square of the linear factor, so the shortfall is made up by its square root, damped
    # because a leaf that grows too far parts company with the branch it hangs from.
    grow = min(1.8, max(1.0, (1.0 / max(keep_fraction, 1e-3)) ** 0.5 * 0.7 + 0.3))

    out_tris = []
    for index, members in enumerate(groups):
        if len(members) < 4 or not chosen[index]:
            continue
        centre = pos[members].mean(axis=0)
        normal = nrm[members].mean(axis=0)
        if np.linalg.norm(normal) < 1e-6:
            normal = np.array([0.0, 1.0, 0.0], np.float32)
        normal = normal / np.linalg.norm(normal)

        # Any frame perpendicular to the card will do; the corners are frame-independent.
        helper = np.array([1.0, 0.0, 0.0]) if abs(normal[0]) < 0.9 else np.array([0.0, 0.0, 1.0])
        tangent = np.cross(normal, helper)
        tangent /= max(np.linalg.norm(tangent), 1e-6)
        bitangent = np.cross(normal, tangent)

        local = pos[members] - centre
        u = local @ tangent
        v = local @ bitangent
        corners = [members[np.argmin(u + v)], members[np.argmax(u + v)],
                   members[np.argmin(u - v)], members[np.argmax(u - v)]]
        if len(set(int(c) for c in corners)) < 4:
            continue

        # Wind them around the centroid so the quad is not bow-tied.
        angles = np.arctan2([v[list(members).index(c)] for c in corners],
                            [u[list(members).index(c)] for c in corners])
        a, b, c, d = [corners[i] for i in np.argsort(angles)]
        if grow > 1.0:
            quad = np.array([a, b, c, d])
            middle = pos[quad].mean(axis=0)
            pos[quad] = middle + (pos[quad] - middle) * grow
        out_tris.append((a, b, c))
        out_tris.append((a, c, d))

    if not out_tris:
        return pos, nrm, uv, tris
    return pos, nrm, uv, np.array(out_tris, dtype=np.int64)


def canopy_normals(pos, nrm, blend=0.75):
    """
    Rebuilds foliage normals as outward rays from the canopy's centre.

    Clustering averages the normals inside each cell, and leaves point every which way, so they
    cancel: the canopy came out near-black because half its normals were noise around zero. A real
    canopy is a soft mass anyway, and lighting it as a sphere is what tree LODs and impostors do.
    The original normals are kept at a low weight so leaf orientation still breaks up the shading.
    """
    centre = pos.mean(axis=0)
    radial = pos - centre
    length = np.linalg.norm(radial, axis=1, keepdims=True)
    radial = np.divide(radial, np.maximum(length, 1e-6))

    keep = np.linalg.norm(nrm, axis=1, keepdims=True)
    original = np.divide(nrm, np.maximum(keep, 1e-6))
    mixed = radial * blend + original * (1.0 - blend)
    return (mixed / np.maximum(np.linalg.norm(mixed, axis=1, keepdims=True), 1e-6)).astype(np.float32)


def unit(nrm):
    """Renormalises; averaged normals are not unit length and some cancel to nearly nothing."""
    length = np.linalg.norm(nrm, axis=1, keepdims=True)
    return np.divide(nrm, np.maximum(length, 1e-6)).astype(np.float32)


def mean_component(tris) -> float:
    """Average triangles per connected component, sampled: enough to tell cards from geometry."""
    sample = tris[: min(len(tris), 60000)]
    parent = {}

    def find(x):
        parent.setdefault(x, x)
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    for a, b, c in sample:
        ra, rb, rc = find(int(a)), find(int(b)), find(int(c))
        if ra != rb:
            parent[rb] = ra
        if ra != rc:
            parent[rc] = ra
    roots = {find(int(t[0])) for t in sample}
    return len(sample) / max(len(roots), 1)


def write_gltf(name: str, out_dir: Path, meshes, materials, textures):
    """Writes a tightly packed .gltf/.bin pair the app's reader consumes directly."""
    out_dir.mkdir(parents=True, exist_ok=True)
    blob = bytearray()
    accessors, views, gltf_meshes = [], [], []

    def add(data: np.ndarray, target: int) -> int:
        raw = data.tobytes()
        while len(blob) % 4:
            blob.append(0)
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(raw), "target": target})
        blob.extend(raw)
        return len(views) - 1

    for mesh in meshes:
        primitives = []
        for part in mesh:
            pos, nrm, uv, tris, material = part
            primitives.append({
                "attributes": {
                    "POSITION": push(accessors, add(pos.astype(np.float32), 34962), FLOAT, "VEC3", len(pos),
                                     pos.min(axis=0).tolist(), pos.max(axis=0).tolist()),
                    "NORMAL": push(accessors, add(nrm.astype(np.float32), 34962), FLOAT, "VEC3", len(nrm)),
                    "TEXCOORD_0": push(accessors, add(uv.astype(np.float32), 34962), FLOAT, "VEC2", len(uv)),
                },
                "indices": push(accessors, add(tris.astype(np.uint32).reshape(-1), 34963),
                                UINT, "SCALAR", tris.size),
                "material": material,
            })
        gltf_meshes.append({"primitives": primitives})

    (out_dir / f"{name}.bin").write_bytes(bytes(blob))
    images = [{"uri": f"textures/{name}"} for name in textures]
    doc = {
        "asset": {"version": "2.0", "generator": "prep-plant.py"},
        "buffers": [{"uri": f"{name}.bin", "byteLength": len(blob)}],
        "bufferViews": views,
        "accessors": accessors,
        "meshes": gltf_meshes,
        "materials": materials,
        "images": images,
        "textures": [{"source": i} for i in range(len(images))],
        "samplers": [{}],
        "scenes": [{"nodes": []}],
        "nodes": [],
    }
    (out_dir / f"{name}.gltf").write_text(json.dumps(doc, indent=1))


def push(accessors, view, component_type, kind, count, mn=None, mx=None):
    entry = {"bufferView": view, "componentType": component_type, "count": count, "type": kind}
    if mn is not None:
        entry["min"], entry["max"] = mn, mx
    accessors.append(entry)
    return len(accessors) - 1


def main():
    asset = sys.argv[1]
    budget = int(next((a.split("=")[1] for a in sys.argv if a.startswith("--budget=")), 12000))
    res = next((a.split("=")[1] for a in sys.argv if a.startswith("--res=")), "1k")
    cache = Path(__file__).resolve().parent / ".plant-cache" / asset

    print(f"{asset}: fetching")
    gltf, buffer, texture_paths = fetch(asset, res, cache)
    listing = json.loads(urllib.request.urlopen(API + asset).read())

    out_dir = OUT_ROOT / asset
    (out_dir / "textures").mkdir(parents=True, exist_ok=True)

    # Which images belong to an alpha-cut material, so only those pay for a PNG.
    cutout_images = set()
    for material in gltf["materials"]:
        if material.get("alphaMode") in ("BLEND", "MASK"):
            ref = material.get("pbrMetallicRoughness", {}).get("baseColorTexture")
            if ref:
                cutout_images.add(gltf["images"][gltf["textures"][ref["index"]]["source"]]["uri"])

    renamed = {}
    for name, path in texture_paths.items():
        target = out_dir / "textures" / Path(name).name
        if name in cutout_images:
            png = target.with_suffix(".png")
            if composite_alpha(asset, res, path, png, listing):
                renamed[name] = png.name
                print(f"    {Path(name).name}: opacity merged in")
                continue
        target.write_bytes(path.read_bytes())

    # Materials keep their alpha mode: the app turns BLEND into a cut-out, which is what foliage
    # needs when nothing sorts it.
    image_names = [renamed.get(name, Path(name).name) for name in texture_paths]
    used_images = {Path(name).name: i for i, name in enumerate(texture_paths)}
    materials = []
    for material in gltf["materials"]:
        pbr = material.get("pbrMetallicRoughness", {})

        def image_of(ref):
            if not ref:
                return None
            source = gltf["textures"][ref["index"]]["source"]
            return used_images.get(Path(gltf["images"][source]["uri"]).name)

        entry = {"name": material.get("name"), "pbrMetallicRoughness": {}}
        for key, target in (("baseColorTexture", "baseColorTexture"),
                            ("metallicRoughnessTexture", "metallicRoughnessTexture")):
            index = image_of(pbr.get(key))
            if index is not None:
                entry["pbrMetallicRoughness"][target] = {"index": index}
        index = image_of(material.get("normalTexture"))
        if index is not None:
            entry["normalTexture"] = {"index": index}
        # Now that the coverage really is in the alpha channel, MASK is the honest mode: the
        # renderer cuts out rather than blending, because scattered foliage writes depth unsorted.
        if material.get("alphaMode") in ("BLEND", "MASK"):
            entry["alphaMode"] = "MASK"
            entry["alphaCutoff"] = 0.35
        materials.append(entry)

    alpha_material = [m.get("alphaMode") in ("BLEND", "MASK") for m in gltf["materials"]]

    out_meshes = []
    for mesh_index, mesh in enumerate(gltf["meshes"]):
        parts, before, after = [], 0, 0
        for primitive in mesh["primitives"]:
            attributes = primitive["attributes"]
            pos = accessor(gltf, buffer, attributes["POSITION"])
            nrm = accessor(gltf, buffer, attributes["NORMAL"]) if "NORMAL" in attributes \
                else np.zeros_like(pos)
            uv = accessor(gltf, buffer, attributes["TEXCOORD_0"]) if "TEXCOORD_0" in attributes \
                else np.zeros((len(pos), 2), np.float32)
            # Bake KHR_texture_transform into the coordinates. island_tree_02 tiles its
            # branch bark 15x, and a reader with no notion of the extension maps the whole
            # strip onto a single texel.
            transform = (gltf["materials"][primitive.get("material", 0)]
                         .get("pbrMetallicRoughness", {})
                         .get("baseColorTexture", {})
                         .get("extensions", {})
                         .get("KHR_texture_transform"))
            if transform:
                uv = uv * np.array(transform.get("scale", [1, 1]), np.float32) \
                     + np.array(transform.get("offset", [0, 0]), np.float32)
            tris = accessor(gltf, buffer, primitive["indices"]).reshape(-1, 3).astype(np.int64)
            material = primitive.get("material", 0)
            before += len(tris)

            # Split the budget by how much of the model each material occupies, so a canopy that is
            # most of the triangles keeps most of the allowance.
            share = max(200, int(budget * len(tris) / sum(
                gltf["accessors"][p["indices"]]["count"] // 3 for p in mesh["primitives"])))

            # Cards or modelled leaves? A card is a flat quad carrying a whole leaf in its alpha,
            # so its component is 2 triangles; a modelled leaf is real geometry and its component
            # is far larger. Dropping components suits the first and guts the second -- Poly Haven
            # models its leaves, so thinning them left a canopy of specks. Measure, do not assume.
            # Alpha materials are ALWAYS atlas-mapped cards, whatever their triangle count, and
            # clustering would average their UVs into the atlas background. Never cluster them.
            foliage = alpha_material[material]
            if foliage:
                pos, nrm, uv, tris = quadify_cards(pos, nrm, uv, tris, share,
                                                   seed=mesh_index * 31 + material)
            else:
                pos, nrm, uv, tris = cluster(pos, nrm, uv, tris, share)
            nrm = canopy_normals(pos, nrm) if foliage else unit(nrm)

            if len(tris) == 0:
                continue
            # Re-index onto only the vertices that survived, so the buffer carries no orphans.
            used = np.unique(tris.reshape(-1))
            remap = np.full(len(pos), -1, np.int64)
            remap[used] = np.arange(len(used))
            parts.append((pos[used], nrm[used], uv[used], remap[tris], material))
            after += len(tris)

        if parts:
            out_meshes.append(parts)
            print(f"  mesh {mesh_index}: {before:>9,} -> {after:>7,} tris")

    write_gltf(asset, out_dir, out_meshes, materials, image_names)
    total = sum(len(part[3]) for mesh in out_meshes for part in mesh)
    print(f"  wrote {out_dir} ({total:,} tris)")


if __name__ == "__main__":
    main()
