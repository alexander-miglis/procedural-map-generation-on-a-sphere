"""
Fetches photographed building surfaces from Poly Haven (CC0) and turns them into the set in
assets/medieval: one layer for every KitMaterial in src/PlanetGen.Rendering/Medieval/KitMesh.cs.

Why this exists: a town is a few thousand walls that all share these few images, each multiplied by
the tint its model asked for. That only works if the images agree with each other: the grain of all
wood runs the same way, the courses of every roof lie level, no corner of a tile is darker than the
rest (it would show as a chequerboard on a long wall), and each surface sits at a brightness a tint
can move from in both directions. The scans agree on none of that, so it is settled here, offline.

For every material this writes

  <material>_albedo.jpg   colour, with part of the scan's ambient occlusion multiplied in.
  <material>_normal.jpg   tangent-space normal, GL convention: x to the right, y UP the image.

and one manifest.json (see `describe`).

What a model may count on, and what the shader has to do:

  up is up      A model's Uv is (metres to the right, metres UP). The first row of an image file is
                its TOP, so sample at (u, -v) / metres, or flip the rows on loading.
  grain         Timber, planks, thatch, straw and rope run along v. Courses of tile, slate, stone and
                brick lie along u.

Usage:  python tools/prep-medieval.py [material ...] [--cache=DIR] [--preview=DIR]

With no material it does them all. Downloads go to a cache in the system's temp folder, not the repo.
--preview writes every surface tiled 3x3, which is how to judge a candidate: look for the repeat.
"""

import hashlib
import json
import sys
import tempfile
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFile

API = "https://api.polyhaven.com/"

# Poly Haven rejects urllib's default agent with a 403.
_opener = urllib.request.build_opener()
_opener.addheaders = [("User-Agent", "planetgen-prep-medieval/1.0")]
urllib.request.install_opener(_opener)
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "medieval"

# An optimised JPEG has to fit Pillow's output buffer whole, and the default is too small for these.
ImageFile.MAXBLOCK = 1 << 24

WORK = 1024      # the scans are worked on at this size
SIZE = 512       # and shipped at this one
LUMA = np.array([0.2126, 0.7152, 0.0722], np.float32)

# How a surface is treated unless its own entry says otherwise.
#
#   metres      width of one tile on the model. None takes the size of the scan.
#   colour      mean colour of the finished albedo, display space 0..1.
#   keep        share of the scan's own colour variation that survives; 0 is a monochrome print.
#   contrast    multiplies the scan's own light and dark.
#   broad       everything wider than this fraction of the tile is evened out.
#   level       evens out whole rows against each other over this fraction of the tile. On a roof one
#               darker course comes back every tile and draws a stripe from verge to verge.
#   relief      multiplies the slopes in the normal map.
#   crop        (left, top, width, height, seam) in fractions of the scan, for scans that show the
#               edge of a roof and so do not repeat as they are. `seam` is the width of the cross-fade.
#   turn        True rotates the scan a quarter turn, for boards photographed lying down.
#   patches     landmarks to paint over, see `retouch`.
DEFAULTS = dict(metres=None, colour=(0.5, 0.5, 0.5), keep=0.6, contrast=1.0, broad=0.12, level=0, relief=1.0,
                crop=None, turn=False, patches=[])

# The order is the layer index and has to be the order of the KitMaterial enum.
TYPES = {
    # Limewash over daub. Nearly white, so that a tint can make it ochre, pink or grey.
    "plaster": dict(asset="yellow_plaster", metres=2.4, colour=(0.80, 0.77, 0.70), keep=0.5, contrast=0.85),
    # The scan is half a metre of one old beam; stretched, because a frame is made of thousands of
    # metres of it and the fine cracks are lost at any distance.
    "timber": dict(asset="rough_wood", metres=0.9, colour=(0.44, 0.37, 0.30), keep=0.8, contrast=0.95,
                   broad=0.05, patches=[(0.12, 0.55, 0.12, 0.62, 0.05), (0.34, 0.30, 0.11, 0.42, 0.03),
                                        (0.33, 0.52, 0.11, 0.42, -0.04), (0.31, 0.74, 0.11, 0.42, 0.05)]),
    "planks": dict(asset="brown_planks_03", metres=1.6, colour=(0.47, 0.41, 0.34), keep=1.0, contrast=0.9,
                   broad=0.25),
    "thatch": dict(asset="reed_roof_04", metres=2.2, colour=(0.57, 0.49, 0.35), keep=0.6, contrast=1.0,
                   broad=0.05, crop=(0.0, 0.16, 0.76, 0.76, 0.08)),
    # Plain clay tiles, green with algae in the scan. Cropped to whole tiles, nine across and eighteen
    # courses, so that the joints meet across the seam.
    "rooftile": dict(asset="red_slate_roof_tiles_01", metres=1.8, colour=(0.54, 0.35, 0.27), keep=0.34,
                     contrast=1.1, broad=0.07, level=0.03, crop=(0.0, 0.205, 0.7207, 0.7480, 0.03)),
    "slate": dict(asset="roof_slates_02", metres=2.6, colour=(0.37, 0.39, 0.42), keep=0.35, contrast=0.9),
    "rubble": dict(asset="castle_wall_slates", colour=(0.55, 0.53, 0.48), keep=0.7, contrast=0.9,
                   patches=[(0.18, 0.49, 0.09, 0.30, 0.06), (0.06, 0.25, 0.07, 0.36, 0.02),
                            (0.95, 0.24, 0.07, -0.42, 0.10)]),
    "ashlar": dict(asset="medieval_blocks_03", colour=(0.66, 0.63, 0.56), keep=0.7, contrast=0.85,
                   broad=0.06),
    "cobble": dict(asset="cobblestone_floor_08", colour=(0.49, 0.47, 0.44), keep=0.8, contrast=0.95),
    "brick": dict(asset="castle_brick_02_red", colour=(0.56, 0.36, 0.28), keep=0.7, contrast=0.9),
    "iron": dict(asset="rust_coarse_01", metres=1.0, colour=(0.26, 0.25, 0.25), keep=0.35, contrast=0.9,
                 broad=0.08),
    "canvas": dict(asset="hessian_380", metres=0.5, colour=(0.78, 0.73, 0.62), keep=0.6, contrast=1.0),
    "rope": dict(make="rope", metres=0.12, colour=(0.62, 0.52, 0.36)),
    "hide": dict(asset="brown_leather", metres=0.8, colour=(0.47, 0.35, 0.25), keep=1.0, contrast=1.2),
    # Nearly white for the same reason as the plaster: banners and awnings are dyed by tint.
    "cloth": dict(asset="rough_linen", metres=0.4, colour=(0.82, 0.81, 0.78), keep=0.2, contrast=1.4),
    # The butt ends of a reed roof, dyed gold, read as a heap of loose straw.
    "straw": dict(asset="riet_01", metres=1.6, colour=(0.69, 0.57, 0.33), keep=0.3, contrast=0.85),
    "earth": dict(asset="dirt", colour=(0.42, 0.35, 0.27), keep=0.9, contrast=1.0),
    "glass": dict(make="glass", metres=0.48, colour=(0.20, 0.24, 0.24)),
}
TYPES = {name: {**DEFAULTS, **spec} for name, spec in TYPES.items()}

# Share of the scan's ambient occlusion that is multiplied into the colour. The renderer has no slot
# for a separate occlusion map, and joints that keep the light of an open face look painted on.
OCCLUSION = 0.6


def fetch(asset: str, cache: Path) -> tuple[dict, dict]:
    """Downloads one asset's maps, keeping them in `cache`. Returns {map: path} and its catalogue entry."""
    folder = cache / asset
    folder.mkdir(parents=True, exist_ok=True)
    listing = json.loads(urllib.request.urlopen(API + "files/" + asset).read())
    info = json.loads(urllib.request.urlopen(API + "info/" + asset).read())

    maps = {}
    for key in ("Diffuse", "nor_gl", "AO", "Rough"):
        if key not in listing:
            continue
        # The normal map as PNG: a JPEG of it has eight-by-eight steps that catch a low sun.
        entry = listing[key]["1k"]["png" if key == "nor_gl" else "jpg"]
        target = folder / entry["url"].rsplit("/", 1)[1]
        if not target.exists() or hashlib.md5(target.read_bytes()).hexdigest() != entry["md5"]:
            print(f"    fetching {target.name} ({entry['size'] / 1e6:.1f} MB)")
            data = urllib.request.urlopen(entry["url"]).read()
            if hashlib.md5(data).hexdigest() != entry["md5"]:
                raise IOError(f"{target.name} arrived damaged; run again")
            target.write_bytes(data)
        maps[key] = target
    return maps, info


def load(path: Path, channels: int) -> np.ndarray:
    """An image as float32 0..1, always three-dimensional."""
    image = Image.open(path)
    if image.mode.startswith("I"):
        data = np.asarray(image, np.float32)[..., None] / 65535.0
        return np.repeat(data, channels, axis=2)
    return np.asarray(image.convert("RGB"), np.float32)[..., :channels] / 255.0


def blur(data: np.ndarray, broad: float) -> np.ndarray:
    """Gaussian blur that wraps around the tile, so a seamless scan stays seamless."""
    size = data.shape[0]
    f = np.fft.fftfreq(size) * size
    kernel = np.exp(-2.0 * (np.pi * broad) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))[..., None]
    return np.fft.ifft2(np.fft.fft2(data, axes=(0, 1)) * kernel, axes=(0, 1)).real.astype(np.float32)


def rows(data: np.ndarray, level: float) -> np.ndarray:
    """What each row of the tile averages to, smoothed over its neighbours above and below."""
    size = data.shape[0]
    f = np.fft.fftfreq(size) * size
    kernel = np.exp(-2.0 * (np.pi * level) ** 2 * f ** 2)[:, None, None]
    mean = data.mean(axis=1, keepdims=True)
    return np.fft.ifft(np.fft.fft(mean, axis=0) * kernel, axis=0).real.astype(np.float32)


def resize(data: np.ndarray, size: int) -> np.ndarray:
    planes = [np.asarray(Image.fromarray(data[..., i]).resize((size, size), Image.LANCZOS))
              for i in range(data.shape[2])]
    return np.stack(planes, axis=2)


def cut(data: np.ndarray, crop: tuple) -> np.ndarray:
    """A piece of a scan that does not repeat, made to repeat by fading its end into its beginning."""
    left, top, width, height, seam = (int(round(c * data.shape[0])) for c in crop)
    for axis, start, length in ((0, top, height), (1, left, width)):
        # Wraps, because these scans do repeat sideways and only the ridge spoils the other direction.
        piece = np.take(data, np.arange(start, start + length + seam), axis=axis, mode="wrap")
        body = np.take(piece, np.arange(length), axis=axis)
        beyond = np.take(piece, np.arange(length, length + seam), axis=axis)
        fade = (np.arange(seam, dtype=np.float32) + 0.5) / seam
        fade = fade.reshape((-1, 1, 1) if axis == 0 else (1, -1, 1))
        head = np.take(body, np.arange(seam), axis=axis) * fade + beyond * (1.0 - fade)
        data = np.concatenate([head, np.take(body, np.arange(seam, length), axis=axis)], axis=axis)
        # The second pass starts from a piece whose first axis has already been cut.
    return resize(data, WORK)


def retouch(data: np.ndarray, patches: list) -> np.ndarray:
    """
    Paints over landmarks with surface from elsewhere on the same tile, the way a photo is retouched.

    Each patch is (u, v, radius, du, dv): the round area at (u, v), counted from the top left corner,
    is replaced by what lies (du, dv) away from it. All in tiles, and all wrapping.
    """
    size = data.shape[0]
    axis = (np.arange(size, dtype=np.float32) + 0.5) / size
    source = data
    for u, v, radius, du, dv in patches:
        x, y = np.abs(axis - u), np.abs(axis - v)
        distance = np.hypot(np.minimum(x, 1.0 - x)[None, :], np.minimum(y, 1.0 - y)[:, None])
        mask = np.clip((radius - distance) / (0.35 * radius), 0.0, 1.0)
        mask = (mask * mask * (3.0 - 2.0 * mask))[..., None]
        moved = np.roll(source, (-round(dv * size), -round(du * size)), axis=(0, 1))
        data = data * (1.0 - mask) + moved * mask
    return data


def surface(maps: dict, key: str, channels: int, spec: dict) -> np.ndarray:
    data = load(maps[key], channels)
    if data.shape[0] != WORK:
        data = resize(data, WORK)
    if spec["crop"]:
        data = cut(data, spec["crop"])
    data = retouch(data, spec["patches"])
    if spec["turn"]:
        data = np.rot90(data).copy()
        if key == "nor_gl":
            # The arrows turn with the picture: what pointed right points up.
            data = np.stack([1.0 - data[..., 1], data[..., 0], data[..., 2]], axis=2)
    return data


def prepare_albedo(diffuse: np.ndarray, occlusion: np.ndarray, spec: dict) -> np.ndarray:
    colour = diffuse * (1.0 - OCCLUSION + OCCLUSION * occlusion)
    average = colour.mean(axis=(0, 1))
    colour = colour * (average / np.maximum(blur(colour, spec["broad"]), 0.02))
    if spec["level"]:
        colour = colour * (average / np.maximum(rows(colour, spec["level"]), 0.02))

    luminance = np.maximum(colour @ LUMA, 1e-3)[..., None]
    stray = colour / luminance
    stray = stray / stray.mean(axis=(0, 1)) - 1.0
    light = np.maximum(1.0 + (luminance / luminance.mean() - 1.0) * spec["contrast"], 0.0)
    # Bend highlights over instead of clipping them: a clipped highlight is a flat white hole.
    light = np.where(light > 1.0, 1.0 + np.tanh((light - 1.0) / 0.7) * 0.7, light)

    target = np.array(spec["colour"], np.float32)
    out = np.maximum(light * (1.0 + stray * spec["keep"]), 0.0) * target
    out = np.clip(out, 0.0, 1.0)
    return np.clip(out * (target / out.mean(axis=(0, 1))), 0.0, 1.0)


def prepare_normal(packed: np.ndarray, spec: dict) -> np.ndarray:
    n = packed * 2.0 - 1.0
    slope = n[..., :2] / np.maximum(n[..., 2:3], 0.15)
    # The mean lean goes to zero: left in, a whole wall is lit as if it stood askew.
    slope -= blur(slope, spec["broad"])
    if spec["level"]:
        slope -= rows(slope, spec["level"])
        # Courses in stronger relief than the others would stripe the roof just as well.
        strength = np.sqrt(rows(slope * slope, spec["level"]))
        slope = slope * (strength.mean(axis=0) / np.maximum(strength, 1e-3))
    slope = resize(slope * spec["relief"], SIZE)
    xyz = np.concatenate([slope, np.ones_like(slope[..., :1])], axis=2)
    xyz /= np.linalg.norm(xyz, axis=2, keepdims=True)
    return xyz * 0.5 + 0.5


def relief_from(height: np.ndarray, depth: float) -> np.ndarray:
    """A normal map for a made-up surface. `depth` is what a height of 1 is, in tiles."""
    step = 2.0 / WORK
    right = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * depth / step
    up = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * depth / step
    slope = resize(np.stack([-right, -up], axis=2).astype(np.float32), SIZE)
    xyz = np.concatenate([slope, np.ones_like(slope[..., :1])], axis=2)
    xyz /= np.linalg.norm(xyz, axis=2, keepdims=True)
    return xyz * 0.5 + 0.5


def grain(seed: int, across: float, along: float) -> np.ndarray:
    """Seamless noise, zero mean and unit spread, stretched by the two blur radii (in tiles)."""
    f = np.fft.fftfreq(WORK) * WORK
    kernel = np.exp(-2.0 * np.pi ** 2 * ((along * f[:, None]) ** 2 + (across * f[None, :]) ** 2))
    white = np.random.default_rng(seed).standard_normal((WORK, WORK))
    out = np.fft.ifft2(np.fft.fft2(white) * kernel).real
    return ((out - out.mean()) / out.std()).astype(np.float32)


def make_rope(spec: dict) -> tuple[np.ndarray, np.ndarray, float]:
    """
    Laid rope: strands that climb across the tile. The library has no scan of one.

    Three strands per tile in both directions, so it repeats and the lay is at forty-five degrees.
    """
    axis = (np.arange(WORK, dtype=np.float32) + 0.5) / WORK
    phase = (3.0 * (axis[None, :] - axis[:, None])) % 1.0
    strand = np.sqrt(np.maximum(1.0 - (2.0 * phase - 1.0) ** 2, 0.0))
    # Yarns follow the strand, so their noise is sheared along it.
    yarn = np.stack([np.roll(row, i) for i, row in enumerate(grain(5, 0.004, 0.05))])
    light = np.clip(0.45 + 0.65 * strand + 0.10 * yarn, 0.1, 1.5)[..., None]
    colour = light * np.array(spec["colour"], np.float32)
    colour *= np.array(spec["colour"], np.float32) / colour.mean(axis=(0, 1))
    return resize(np.clip(colour, 0, 1), SIZE), relief_from(strand + 0.05 * yarn, 0.05), 0.9


def make_glass(spec: dict) -> tuple[np.ndarray, np.ndarray, float]:
    """
    Leaded lights: small diamond panes, each cut from a different piece and seated at its own angle.

    Four panes across and three up. That each one leans a little is what makes old glass glitter
    instead of mirroring the sky in one sheet. The library has no scan of a window.
    """
    axis = (np.arange(WORK, dtype=np.float32) + 0.5) / WORK
    a = 4.0 * axis[None, :] + 3.0 * axis[:, None]
    b = 4.0 * axis[None, :] - 3.0 * axis[:, None]
    # The panes are the cells of the two diagonals; the tile repeats after seven and one steps, so
    # the pane numbers are taken modulo the lattice through the position of the pane's centre.
    i, j = np.floor(a), np.floor(b)
    centre_x = ((i + j + 1.0) / 8.0) % 1.0
    centre_y = ((i - j) / 6.0) % 1.0
    pane = np.round(centre_x * 8.0) * 31 + np.round(centre_y * 6.0) * 7
    rng = np.random.default_rng(11)
    table = rng.standard_normal((4096, 3)).astype(np.float32)
    own = np.clip(table, -1.3, 1.3)[pane.astype(int) % 4096]

    edge = np.minimum(np.minimum(a % 1.0, 1.0 - a % 1.0), np.minimum(b % 1.0, 1.0 - b % 1.0))
    lead = np.clip((0.085 - edge) / 0.02, 0.0, 1.0)
    ripple = grain(3, 0.02, 0.02)
    light = (1.0 + 0.16 * own[..., 0] + 0.05 * ripple)[..., None]
    pane_colour = np.array(spec["colour"], np.float32) * light * (1.0 + 0.05 * own * np.array([1.0, 0.4, 1.2]))
    colour = pane_colour * (1.0 - lead[..., None]) + np.array([0.21, 0.21, 0.22]) * lead[..., None]
    colour = np.clip(colour, 0.0, 1.0).astype(np.float32)

    # The lead is a rounded bar standing proud of the glass.
    bar = np.sqrt(np.clip(1.0 - (edge / 0.085) ** 2, 0.0, 1.0))
    normal = relief_from((bar + 0.02 * ripple).astype(np.float32), 0.012)
    lean = resize(own[..., 1:3] * (1.0 - lead[..., None]), SIZE) * 0.035
    normal[..., :2] = np.clip(normal[..., :2] + lean, 0.0, 1.0)
    return resize(colour, SIZE), normal, 0.22


def save(data: np.ndarray, path: Path, quality: int):
    # Full chroma resolution: a normal map is not a colour, and thin mortar joints are.
    Image.fromarray((np.clip(data, 0, 1) * 255.0 + 0.5).astype(np.uint8)).save(
        path, quality=quality, optimize=True, subsampling=0)


def describe(layer: int, spec: dict, source: str, metres: float, albedo: Path, normal: Path,
             roughness: float) -> dict:
    """
    One manifest entry. The average is read back from the file as shipped, in display space like every
    other colour in the renderer: it is what a far model that skips the texture should be painted.
    """
    shipped = np.asarray(Image.open(albedo), np.float32) / 255.0
    return {
        "layer": layer,
        "source": source,
        "albedo": albedo.name,
        "normal": normal.name,
        "metres": round(metres, 3),
        "meanAlbedo": [round(float(c), 4) for c in shipped.mean(axis=(0, 1))],
        "meanRoughness": round(roughness, 3),
    }


def preview(manifest: dict, folder: Path):
    folder.mkdir(parents=True, exist_ok=True)
    for kind in ("albedo", "normal"):
        cell, columns = 360, 6
        sheet = Image.new("RGB", (cell * columns, (cell + 16) * ((len(manifest) + columns - 1) // columns)))
        draw = ImageDraw.Draw(sheet)
        for i, (name, entry) in enumerate(manifest.items()):
            x, y = cell * (i % columns), (cell + 16) * (i // columns)
            small = Image.open(OUT / entry[kind]).resize((cell // 3, cell // 3), Image.LANCZOS)
            for k in range(9):
                sheet.paste(small, (x + k % 3 * small.width, y + 16 + k // 3 * small.height))
            draw.text((x + 3, y + 2), f"{entry['layer']} {name}  {entry['metres']} m", fill="white")
        sheet.save(folder / f"materials_{kind}.png")
    print(f"previews in {folder}")


def main():
    options = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--") and "=" in a)
    wanted = [a for a in sys.argv[1:] if not a.startswith("--")] or list(TYPES)
    unknown = [name for name in wanted if name not in TYPES]
    if unknown:
        sys.exit(f"unknown material {', '.join(unknown)}; known: {', '.join(TYPES)}")
    cache = Path(options.get("cache", Path(tempfile.gettempdir()) / "planetgen-medieval-cache"))

    OUT.mkdir(parents=True, exist_ok=True)
    manifest_path = OUT / "manifest.json"
    known = json.loads(manifest_path.read_text()) if manifest_path.exists() else {}

    for layer, (name, spec) in enumerate(TYPES.items()):
        if name not in wanted:
            continue
        albedo_path, normal_path = OUT / f"{name}_albedo.jpg", OUT / f"{name}_normal.jpg"
        if "make" in spec:
            source, metres = "generated by tools/prep-medieval.py", spec["metres"]
            colour, normal, roughness = {"rope": make_rope, "glass": make_glass}[spec["make"]](spec)
        else:
            source = spec["asset"]
            maps, info = fetch(source, cache)
            # The catalogue gives millimetres of real surface.
            metres = spec["metres"] or max(info["dimensions"]) / 1000.0
            occlusion = surface(maps, "AO", 1, spec) if "AO" in maps else np.ones((WORK, WORK, 1), np.float32)
            colour = resize(prepare_albedo(surface(maps, "Diffuse", 3, spec), occlusion, spec), SIZE)
            normal = prepare_normal(surface(maps, "nor_gl", 3, spec), spec)
            roughness = float(load(maps["Rough"], 1).mean()) if "Rough" in maps else 0.9
        save(colour, albedo_path, 88)
        save(normal, normal_path, 88)
        known[name] = describe(layer, spec, source, metres, albedo_path, normal_path, roughness)
        print(f"{layer:2} {name}: {source}, {metres:.2f} m a tile, roughness {roughness:.2f}, "
              f"{(albedo_path.stat().st_size + normal_path.stat().st_size) / 1e3:.0f} kB")

    manifest = {name: known[name] for name in TYPES if name in known}
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", newline="\n")
    print(f"wrote {OUT} ({sum(f.stat().st_size for f in OUT.iterdir()) / 1e6:.1f} MB)")
    if "preview" in options:
        preview(manifest, Path(options["preview"]))


if __name__ == "__main__":
    main()
