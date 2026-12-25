"""
Fetches photographed rock surfaces from Poly Haven (CC0) and turns them into the set in assets/rock.

Why this exists: a scan is made to be looked at once, on one wall. A mountain repeats it hundreds of
times, and what the eye picks up then is not the rock but the repeat: one corner a little brighter
than the rest becomes a chequerboard, one orange leaf becomes a polka dot. The scans also arrive as
four separate maps at whatever exposure the photographer liked. So each surface is evened out, set to
a believable brightness for its kind of rock, and packed into two images, once, here, offline.

For every rock type this writes

  <type>_albedo.jpg   colour, with part of the scan's ambient occlusion multiplied in.
  <type>_normal.jpg   r, g = tangent-space normal x, y;  b = height, 0.5 at the average surface.
                      z is not stored: it is sqrt(1 - x*x - y*y), always positive.

and one manifest.json describing them all (see `describe`).

What happens to a surface, and why:

  evening out   Everything broader than about a quarter of a tile is divided out of the colour, per
                channel, and subtracted from the normal and height. Colour, relief AND the strength of
                the local contrast all count: a tile whose left half is smooth and whose right half is
                cracked shows as stripes even when both halves average the same grey. Every blur runs
                through an FFT, which wraps around the edges, so a seamless scan stays seamless.

                The same goes for any line that crosses the tile from edge to edge (see `lines`).

  landmarks     The one feature everybody's eye finds, such as a black hole in a grey wall, is painted
                over with rock from another part of the tile (see `retouch`).

  stray hues    Leaves and sprigs lying on the rock are pulled back to the colour around them. They
                are tiny, but they are the only green on the tile, so they give the repeat away.

  exposure      Each type is scaled to a target brightness, chosen from the reflectance of the real
                rock, so basalt is darker than limestone by the right amount and not by the accident of
                two photo shoots.

Usage:  python tools/prep-rock.py [type ...] [--cache=DIR] [--preview=DIR]

With no type it does them all. Downloads go to a cache in the system's temp folder, not the repo.
--preview writes every surface tiled 4x4, and all of them side by side, which is how to judge a
candidate: look for the repeat, not at the rock.
"""

import hashlib
import json
import sys
import tempfile
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image, ImageFile

API = "https://api.polyhaven.com/"

# Poly Haven rejects urllib's default agent with a 403.
_opener = urllib.request.build_opener()
_opener.addheaders = [("User-Agent", "planetgen-prep-rock/1.0")]
urllib.request.install_opener(_opener)
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets" / "rock"

# An optimised JPEG has to fit Pillow's output buffer whole, and the default is too small for these.
ImageFile.MAXBLOCK = 1 << 24

SIZE = 1024
LUMA = np.array([0.2126, 0.7152, 0.0722], np.float32)

# How a surface is treated unless its own entry says otherwise.
#
#   broad       blur radius of the evening out, as a fraction of the tile. Smaller removes more.
#   contrast    spread of the luminance around its mean, relative to that mean.
#   highlight   how much brighter than the average a texel may be, relative to it.
#   hue         how far a texel's hue may stray from its surroundings, or None to leave it alone.
#   patches     landmarks to paint over, see `retouch`.
DEFAULTS = dict(broad=0.06, contrast=0.18, highlight=0.8, hue=None, patches=[])

# The order is the layer index in the manifest, so append rather than reorder.
#
#   asset       Poly Haven name.
#   brightness  mean luminance of the finished albedo, display space 0..1.
#   saturation  multiplies the scan's own colourfulness; 1 leaves it as photographed.
TYPES = {
    "granite": dict(
        asset="marble_cliff_05", brightness=0.57, saturation=0.9, broad=0.08,
        patches=[(0.89, 0.17, 0.09, -0.33, 0.33), (0.62, 0.86, 0.06, -0.40, -0.12)]),
    "sandstone": dict(
        asset="cliff_side", brightness=0.50, saturation=0.7, broad=0.05,
        patches=[(0.92, 0.32, 0.10, -0.42, 0.24), (0.65, 0.26, 0.09, -0.40, 0.0)]),
    # The scan is laced with pale veins, and at full strength they turn basalt into black marble.
    "basalt": dict(
        asset="dark_rock", brightness=0.25, saturation=0.5, broad=0.08, contrast=0.20, highlight=0.3,
        patches=[(0.12, 0.54, 0.10, 0.10, 0.18), (0.62, 0.54, 0.09, 0.20, 0.20)]),
    "limestone": dict(
        asset="marble_cliff_06", brightness=0.68, saturation=0.45,
        patches=[(0.31, 0.56, 0.07, 0.42, -0.30), (0.51, 0.67, 0.08, -0.30, 0.21),
                 (0.015, 0.25, 0.07, 0.24, -0.12)]),
    "schist": dict(
        asset="lichen_rock", brightness=0.36, saturation=0.5, broad=0.05, contrast=0.22,
        patches=[(0.64, 0.14, 0.09, -0.40, 0.08), (0.80, 0.07, 0.09, -0.52, 0.04),
                 (0.85, 0.42, 0.12, -0.11, 0.51), (0.35, 0.72, 0.09, 0.40, 0.08),
                 (0.18, 0.84, 0.09, 0.45, 0.04), (0.32, 0.83, 0.10, 0.29, -0.53)]),
    # Dead leaves and green sprigs lie between the stones: the large ones are painted over, the hue
    # limit takes the colour out of the rest.
    "scree": dict(
        asset="gray_rocks", brightness=0.50, saturation=1.0, broad=0.10, contrast=0.20, hue=0.03,
        patches=[(0.17, 0.75, 0.06, 0.28, -0.42), (0.83, 0.77, 0.06, -0.40, -0.40),
                 (0.65, 0.92, 0.05, -0.30, -0.55), (0.89, 0.30, 0.05, -0.45, 0.10),
                 (0.785, 0.896, 0.045, -0.38, 0.10), (0.78, 0.21, 0.045, -0.30, 0.25)]),
    # Not a rock: the ground between them. Its own patches of green and dead grass are wanted, so it
    # is evened out more broadly than the rest; the renderer brings the climate's colour.
    "turf": dict(
        asset="grass_ground", brightness=0.42, saturation=1.2, broad=0.12, contrast=0.20,
        patches=[(0.861, 0.133, 0.045, -0.35, 0.35), (0.694, 0.65, 0.08, -0.35, 0.35),
                 (0.353, 0.283, 0.04, -0.35, 0.35), (0.572, 0.109, 0.05, -0.35, 0.35)]),
    # What lies on the shore. Sand is nearly one colour, so its light and dark must come from the relief;
    # the renderer brings the colour, from coral white to the black of a volcano's coast.
    "sand": dict(asset="sand_03", brightness=0.60, saturation=0.4, broad=0.10, contrast=0.10, hue=0.02),
    # Seen from the air these ripples are metres long. Drawn at a tenth of that they are what wind and
    # tide leave on a beach.
    "ripples": dict(asset="aerial_beach_01", brightness=0.60, saturation=0.4, broad=0.10, contrast=0.09),
    "pebbles": dict(asset="ganges_river_pebbles", brightness=0.44, saturation=0.9, broad=0.14, contrast=0.34),
    "shells": dict(asset="shell_floor_01", brightness=0.64, saturation=0.5, broad=0.10, contrast=0.16),
}
TYPES = {name: {**DEFAULTS, **spec} for name, spec in TYPES.items()}

# Share of the scan's ambient occlusion that is multiplied into the colour. The renderer has no slot
# for a separate occlusion map, and cracks that keep the light of an open face look painted on. Not
# all of it, because the sun reaches into a crack that the sky does not.
OCCLUSION = 0.5


def fetch(asset: str, cache: Path) -> tuple[dict, dict]:
    """Downloads one asset's maps, keeping them in `cache`. Returns {map: path} and its catalogue entry."""
    folder = cache / asset
    folder.mkdir(parents=True, exist_ok=True)
    listing = json.loads(urllib.request.urlopen(API + "files/" + asset).read())
    info = json.loads(urllib.request.urlopen(API + "info/" + asset).read())

    maps = {}
    # PNG throughout: these are 16-bit, and a JPEG height map has steps in it that come out as
    # terraces in the relief.
    for key in ("Diffuse", "nor_gl", "Displacement", "AO", "Rough"):
        entry = listing[key]["1k"]["png"]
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
    """An image as float32 0..1, SIZE x SIZE x channels (or x nothing for one channel)."""
    image = Image.open(path)
    if channels == 3:
        image = image.convert("RGB")
        scale = 255.0
    else:
        # A 16-bit grey PNG opens as I;16, an 8-bit one as L, and one with three equal channels as RGB.
        scale = 65535.0 if image.mode.startswith("I") else 255.0
        if image.mode not in ("L", "I", "I;16"):
            image = image.convert("L")
    data = np.asarray(image, np.float32) / scale
    if data.shape[:2] != (SIZE, SIZE):
        raise ValueError(f"{path.name} is {data.shape[1]}x{data.shape[0]}, expected {SIZE}x{SIZE}")
    return data


def blur(data: np.ndarray, broad: float) -> np.ndarray:
    """Gaussian blur that wraps around the tile. `broad` is its sigma as a fraction of the tile."""
    f = np.fft.fftfreq(SIZE) * SIZE
    kernel = np.exp(-2.0 * (np.pi * broad) ** 2 * (f[:, None] ** 2 + f[None, :] ** 2))
    if data.ndim == 3:
        kernel = kernel[..., None]
    return np.fft.ifft2(np.fft.fft2(data, axes=(0, 1)) * kernel, axes=(0, 1)).real.astype(np.float32)


def even_contrast(detail: np.ndarray, broad: float) -> np.ndarray:
    """
    A gain that brings the strength of `detail` (zero-mean) to the same level all over the tile.

    Only part of the way, and within limits: rock IS smooth in one place and broken in the next, and
    forcing them equal turns the smooth part into amplified film grain.
    """
    power = detail * detail if detail.ndim == 2 else (detail * detail).sum(axis=2)
    strength = np.sqrt(np.maximum(blur(power, broad), 1e-8))
    return np.clip((np.sqrt(power.mean()) / strength) ** 0.7, 0.6, 1.6)


def lines(data: np.ndarray) -> np.ndarray:
    """
    How far each whole row and each whole column sits from the average, as an image to subtract.

    A bed of darker rock that crosses the tile is narrow enough to survive the broad evening out, and
    then every repeat continues it and it runs across the mountain as a stripe. Taking out the row's
    average leaves the bed visible as rock, piece by piece, while the line as a whole adds up to
    nothing from afar. The profile is smoothed to the width of a bed: matched texel by texel, a crack
    that runs through half the row would leave its bright ghost in the other half.
    """
    f = np.fft.fftfreq(SIZE) * SIZE
    kernel = np.exp(-2.0 * (np.pi * 0.01) ** 2 * f ** 2)
    kernel[0] = 0.0
    out = np.zeros_like(data)
    for axis in (0, 1):
        profile = data.mean(axis=axis)
        weight = kernel if profile.ndim == 1 else kernel[:, None]
        smooth = np.fft.ifft(np.fft.fft(profile, axis=0) * weight, axis=0).real.astype(np.float32)
        out += np.expand_dims(smooth, axis)
    return out


def retouch(data: np.ndarray, patches: list) -> np.ndarray:
    """
    Paints over landmarks with rock from elsewhere on the same tile, the way a photo is retouched.

    Each patch is (u, v, radius, du, dv): the round area at (u, v), counted from the top left corner,
    is replaced by what lies (du, dv) away from it. All in tiles, and all wrapping. Every map gets the
    same patches, so colour, normal and height still describe one surface.
    """
    axis = (np.arange(SIZE, dtype=np.float32) + 0.5) / SIZE
    source = data
    for u, v, radius, du, dv in patches:
        x = np.abs(axis - u)
        y = np.abs(axis - v)
        distance = np.hypot(np.minimum(x, 1.0 - x)[None, :], np.minimum(y, 1.0 - y)[:, None])
        # A ragged edge, so that the patch does not read as a disc.
        angle = np.arctan2(axis[:, None] - v, axis[None, :] - u)
        distance = distance * (1.0 + 0.10 * np.sin(angle * 5.0 + 9.0 * u) + 0.06 * np.sin(angle * 11.0 + 7.0 * v))
        mask = np.clip((radius - distance) / (0.25 * radius), 0.0, 1.0)
        mask = mask * mask * (3.0 - 2.0 * mask)
        if data.ndim == 3:
            mask = mask[..., None]
        moved = np.roll(source, (-round(dv * SIZE), -round(du * SIZE)), axis=(0, 1))
        data = data * (1.0 - mask) + moved * mask
    return data


def prepare_albedo(diffuse: np.ndarray, occlusion: np.ndarray, spec: dict) -> np.ndarray:
    broad = spec["broad"]
    colour = diffuse * (1.0 - OCCLUSION + OCCLUSION * occlusion)[..., None]

    # Broad drift, per channel, so a rusty corner goes as well as a dark one.
    average = colour.mean(axis=(0, 1))
    colour = colour * (average / np.maximum(blur(colour, broad), 0.02))
    colour = colour * (average / np.maximum(average + lines(colour), 0.02))

    # From here on brightness and hue are handled apart: hue as the ratio of each channel to
    # luminance, which stays put when the brightness is changed.
    luminance = np.maximum(colour @ LUMA, 1e-3)
    hue = colour / luminance[..., None]
    if spec["hue"] is not None:
        around = blur(hue, 0.03)
        stray = hue - around
        distance = np.linalg.norm(stray, axis=2, keepdims=True)
        hue = around + stray * np.minimum(1.0, spec["hue"] / np.maximum(distance, 1e-6))
    hue = 1.0 + (hue - 1.0) * spec["saturation"]

    detail = luminance / luminance.mean() - 1.0
    detail -= blur(detail, broad)
    detail *= even_contrast(detail, broad)
    detail -= detail.mean() + lines(detail)
    detail *= spec["contrast"] / detail.std()
    # Bend the extremes over instead of clipping them: a clipped highlight is a flat white hole.
    top = spec["highlight"]
    detail = np.where(detail > 0, np.tanh(detail / top) * top, np.tanh(detail / 0.9) * 0.9)

    out = np.maximum(1.0 + detail, 0.0)[..., None] * hue
    out *= spec["brightness"] / (out @ LUMA).mean()
    return np.clip(out, 0.0, 1.0)


def height_range(slope: np.ndarray, height: np.ndarray, metres: float) -> tuple[float, float]:
    """
    How many metres the scan's 0..1 displacement spans, found from its normal map.

    The library does not publish the figure, but both maps describe the same surface, so the slope in
    one is the gradient of the other times the unknown scale. Also returns the correlation of the two.
    It is near 1 only if they agree on which way is up, so it catches a DirectX-convention normal map.
    """
    # Compared at the scale of stones and ledges. At single texels the two maps are filtered
    # differently, and a sheer edge is steeper than any height map can say, so the fit comes out low.
    width = 8.0 / SIZE
    smooth = blur(height, width)
    step = 2.0 * metres / SIZE
    right = (np.roll(smooth, -1, 1) - np.roll(smooth, 1, 1)) / step
    # Rows run downwards and the normal's y points up the image.
    up = (np.roll(smooth, 1, 0) - np.roll(smooth, -1, 0)) / step
    gradient = np.stack([right, up], axis=2)
    measured = blur(slope, width)
    gradient -= gradient.mean(axis=(0, 1))
    measured = measured - measured.mean(axis=(0, 1))
    dot, own = float((gradient * measured).sum()), float((gradient * gradient).sum())
    return dot / own, dot / float(np.sqrt(own * (measured * measured).sum()))


def prepare_relief(normal: np.ndarray, height: np.ndarray, metres: float, spec: dict):
    """Evens out the normal and the height and packs them into one image."""
    broad = spec["broad"]
    n = normal * 2.0 - 1.0
    z = np.maximum(n[..., 2:3], 0.15)
    slope = -n[..., :2] / z
    span, agreement = height_range(slope, height, metres)

    # The mean lean goes to zero, broadly and overall. Left in, one flank of the tile faces the sun a
    # little more than the other, and the repeat that was taken out of the colour returns as light.
    slope -= blur(slope, broad)
    slope *= even_contrast(slope, broad)[..., None]
    slope -= slope.mean(axis=(0, 1)) + lines(slope)
    xyz = np.concatenate([-slope, np.ones_like(slope[..., :1])], axis=2)
    xyz /= np.linalg.norm(xyz, axis=2, keepdims=True)

    level = height - blur(height, broad)
    # Mapped by its extremes less a few outlying texels, about the average surface at 0.5.
    reach = float(np.percentile(np.abs(level), 99.8))
    packed = np.concatenate([xyz[..., :2] * 0.5 + 0.5, (level / reach * 0.5 + 0.5)[..., None]], axis=2)
    return np.clip(packed, 0.0, 1.0), abs(span) * 2.0 * reach, agreement


def save(data: np.ndarray, path: Path, quality: int, colour: bool):
    """
    JPEG at full chroma resolution. The relief image is stored as three plain channels instead of
    luminance and chroma, because its channels are not a colour: the usual conversion mixes the height
    into the normal, and costs five times the height error for the same file size.
    """
    how = dict(subsampling=0) if colour else dict(keep_rgb=True)
    Image.fromarray((data * 255.0 + 0.5).astype(np.uint8)).save(path, quality=quality, optimize=True, **how)


def describe(layer: int, spec: dict, info: dict, metres: float, albedo: Path, normal: Path,
             roughness: float, height_metres: float) -> dict:
    """
    One manifest entry. Averages are read back from the files as shipped, in display space like every
    other colour in the renderer, so dividing by meanAlbedo gives a texture that averages to exactly 1.
    """
    shipped = np.asarray(Image.open(albedo), np.float32) / 255.0
    return {
        "layer": layer,
        "source": spec["asset"],
        "sourceName": info["name"],
        "albedo": albedo.name,
        "normal": normal.name,
        "metres": round(metres, 3),
        "heightMetres": round(height_metres, 3),
        "meanAlbedo": [round(float(c), 4) for c in shipped.mean(axis=(0, 1))],
        "meanRoughness": round(roughness, 3),
    }


def tiled(image: Image.Image, count: int, size: int) -> Image.Image:
    small = image.resize((size // count, size // count), Image.LANCZOS)
    sheet = Image.new("RGB", (size, size))
    for y in range(count):
        for x in range(count):
            sheet.paste(small, (x * small.width, y * small.height))
    return sheet


def preview(manifest: dict, folder: Path):
    folder.mkdir(parents=True, exist_ok=True)
    names = list(manifest)
    beside = Image.new("RGB", (600 * 3, 600 * ((len(names) + 2) // 3)))
    for i, name in enumerate(names):
        for kind in ("albedo", "normal"):
            tiled(Image.open(OUT / manifest[name][kind]), 4, 2048).save(folder / f"{name}_{kind}_4x4.png")
        one = Image.open(OUT / manifest[name]["albedo"]).resize((600, 600), Image.LANCZOS)
        beside.paste(one, (600 * (i % 3), 600 * (i // 3)))
    beside.save(folder / "all.png")
    print(f"previews in {folder}")


def main():
    options = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--") and "=" in a)
    wanted = [a for a in sys.argv[1:] if not a.startswith("--")] or list(TYPES)
    unknown = [name for name in wanted if name not in TYPES]
    if unknown:
        sys.exit(f"unknown rock type {', '.join(unknown)}; known: {', '.join(TYPES)}")
    cache = Path(options.get("cache", Path(tempfile.gettempdir()) / "planetgen-rock-cache"))

    OUT.mkdir(parents=True, exist_ok=True)
    manifest_path = OUT / "manifest.json"
    known = json.loads(manifest_path.read_text()) if manifest_path.exists() else {}

    for layer, (name, spec) in enumerate(TYPES.items()):
        if name not in wanted:
            continue
        print(f"{name}: {spec['asset']}")
        maps, info = fetch(spec["asset"], cache)
        # The catalogue gives millimetres of real surface.
        metres = max(info["dimensions"]) / 1000.0

        albedo_path, normal_path = OUT / f"{name}_albedo.jpg", OUT / f"{name}_normal.jpg"
        def surface(key: str, channels: int) -> np.ndarray:
            return retouch(load(maps[key], channels), spec["patches"])

        save(prepare_albedo(surface("Diffuse", 3), surface("AO", 1), spec), albedo_path, 92, colour=True)
        relief, height_metres, agreement = prepare_relief(
            surface("nor_gl", 3), surface("Displacement", 1), metres, spec)
        save(relief, normal_path, 93, colour=False)

        known[name] = describe(layer, spec, info, metres, albedo_path, normal_path,
                               float(load(maps["Rough"], 1).mean()), height_metres)
        print(f"  {metres:.2f} m a tile, relief {height_metres * 100:.1f} cm, normal agrees with height "
              f"{agreement:+.2f}, {(albedo_path.stat().st_size + normal_path.stat().st_size) / 1e6:.2f} MB")
        if agreement < 0.5:
            print("  WARNING: the normal and height maps disagree; is the normal map GL convention?")

    manifest = {name: known[name] for name in TYPES if name in known}
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", newline="\n")
    print(f"wrote {OUT} ({sum(f.stat().st_size for f in OUT.iterdir()) / 1e6:.1f} MB)")
    if "preview" in options:
        preview(manifest, Path(options["preview"]))


if __name__ == "__main__":
    main()
