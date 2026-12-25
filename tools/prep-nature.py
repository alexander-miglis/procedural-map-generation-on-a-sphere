"""
Makes assets/nature: the leaf sprays, barks and stone that the app's own tree and rock builders are
skinned with. One 512 px square per material, WebP with alpha.

The scans in the library are whole plants, far too heavy to scatter, and there is no spruce among
them that could be. What they do have is good photographs of single leaves and twigs. So this takes
those apart and lays them out again as sprays: a bough of fir twigs, a branch of oak leaves, a fan of
pine shoots. The app hangs the sprays on trees it grows itself (see TreeGrower.cs), which costs a
few hundred triangles a tree and no geometry in the repository.

Every source is from Poly Haven, CC0. Raw downloads go to tools/.plant-cache, which git ignores.

Usage:  python tools/prep-nature.py [sheet.png]        # the argument also writes a contact sheet
"""
import json
import math
import random
import sys
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
CACHE = ROOT / "tools" / ".plant-cache" / "nature"
OUT = ROOT / "assets" / "nature"
AGENT = {"User-Agent": "asset-fetch/1.0"}
WORK, SIZE = 1024, 512


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=60).read()


def fetch(asset, map_name):
    """One 1k map of an asset, from the cache if it is there."""
    CACHE.mkdir(parents=True, exist_ok=True)
    have = list(CACHE.glob(f"{asset}.{map_name}.*"))
    if have:
        return Image.open(have[0])
    listing = CACHE / f"{asset}.json"
    if not listing.exists():
        listing.write_bytes(get("https://api.polyhaven.com/files/" + asset))
    kinds = json.loads(listing.read_text())[map_name]["1k"]
    kind = "jpg" if "jpg" in kinds else "png"
    path = CACHE / f"{asset}.{map_name}.{kind}"
    path.write_bytes(get(kinds[kind]["url"]))
    return Image.open(path)


class Leaves:
    """An atlas of cut-outs; sprites are asked for by the box they lie in."""

    def __init__(self, asset, colour, alpha):
        self.rgb = fetch(asset, colour).convert("RGB").resize((1024, 1024))
        self.a = fetch(asset, alpha).convert("L").resize((1024, 1024))

    def cut(self, box, base="bottom", mask=None):
        """The sprite with its stalk end at the bottom. `base` says which side the stalk is on now."""
        im = self.rgb.crop(box).convert("RGBA")
        a = self.a.crop(box)
        if mask:                    # polygon, in the box's own fractions, that keeps out neighbours
            m = Image.new("L", a.size, 0)
            ImageDraw.Draw(m).polygon([(x * a.width, y * a.height) for x, y in mask], fill=255)
            a = Image.fromarray(np.minimum(np.array(a), np.array(m)))
        im.putalpha(a)
        turn = {"bottom": 0, "top": 180, "left": 90, "right": -90}[base]
        return im.rotate(turn, expand=True) if turn else im


def grade(im, bright=1.0, sat=1.0, tint=(1, 1, 1)):
    a = im.getchannel("A") if im.mode == "RGBA" else None
    rgb = ImageEnhance.Color(im.convert("RGB")).enhance(sat)
    v = np.asarray(rgb, np.float32) * bright * np.array(tint, np.float32)
    out = Image.fromarray(np.clip(v, 0, 255).astype(np.uint8))
    if a is not None:
        out.putalpha(a)
    return out


class Card:
    """A sheet to lay sprites on. The stem enters at the bottom, in the middle."""

    def __init__(self):
        self.im = Image.new("RGBA", (WORK, WORK), (0, 0, 0, 0))

    def put(self, sprite, x, y, angle, height, squeeze=1.0, flip=False, foot=0.5, shade=1.0):
        """Stands a sprite with its stalk at (x, y), leaning `angle` degrees clockwise from up."""
        w = max(2, int(sprite.width * height / sprite.height * squeeze))
        s = sprite.resize((w, max(2, int(height))), Image.LANCZOS)
        if flip:
            s = s.transpose(Image.FLIP_LEFT_RIGHT)
            foot = 1 - foot
        if shade != 1.0:
            s = grade(s, shade)
        # Turned about its stalk: centre the stalk in a square first.
        r = int(math.hypot(s.width, s.height)) + 2
        big = Image.new("RGBA", (2 * r, 2 * r), (0, 0, 0, 0))
        big.paste(s, (int(r - s.width * foot), r - s.height))
        big = big.rotate(-angle, Image.BICUBIC)
        self.im.alpha_composite(big.crop(self._inside(big, x - r, y - r)), (max(0, int(x - r)), max(0, int(y - r))))

    @staticmethod
    def _inside(big, left, top):
        left, top = int(left), int(top)
        return (max(0, -left), max(0, -top), min(big.width, WORK - left), min(big.height, WORK - top))

    def stem(self, points, width, colour):
        d = ImageDraw.Draw(self.im)
        n = len(points) - 1
        for i in range(n):
            w = max(2, int(width * (1 - 0.8 * i / n)))
            d.line([points[i], points[i + 1]], fill=colour + (255,), width=w)
            x, y = points[i]
            d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=colour + (255,))


def finish(im, cover=True):
    """Down to size, with the colour of the leaves spread into the gaps so that no mip goes dark."""
    im = im.convert("RGBA")
    a = np.asarray(im, np.float32)
    rgb, al = a[..., :3], a[..., 3:4] / 255
    small_a = np.asarray(im.getchannel("A").resize((SIZE, SIZE), Image.BOX), np.float32)[..., None] / 255
    pre = Image.merge("RGB", [Image.fromarray(np.uint8(np.clip(rgb[..., c] * al[..., 0], 0, 255))) for c in range(3)])
    pre = np.asarray(pre.resize((SIZE, SIZE), Image.BOX), np.float32)
    base = pre / np.maximum(small_a, 1e-3)
    filled = np.where(small_a > 0.02, base, 0)
    weight = (small_a > 0.02).astype(np.float32)
    # Push the colours down a pyramid and pull them back up into whatever is empty.
    levels = [(filled * weight, weight)]
    while levels[-1][0].shape[0] > 1:
        c, w = levels[-1]
        h = c.shape[0] // 2
        levels.append((c.reshape(h, 2, h, 2, 3).sum((1, 3)), w.reshape(h, 2, h, 2, 1).sum((1, 3))))
    colour = levels[-1][0] / np.maximum(levels[-1][1], 1e-6)
    for c, w in reversed(levels[:-1]):
        up = colour.repeat(2, 0).repeat(2, 1)
        colour = np.where(w > 0, c / np.maximum(w, 1e-6), up)
    out = np.concatenate([np.clip(colour, 0, 255), small_a * 255], -1)
    return Image.fromarray(np.uint8(np.round(out)), "RGBA")


def solid(im, bright=1.0, sat=1.0, tint=(1, 1, 1), mean=None, tile=True):
    """Something that covers all it is laid on. Its alpha is how high each point stands, for relief."""
    im = im.convert("RGB").resize((WORK, WORK), Image.LANCZOS)
    v = np.asarray(im, np.float32)
    if tile:
        # Cross-faded with itself shifted by half, so that the edges meet.
        ramp = np.minimum(np.arange(WORK), WORK - 1 - np.arange(WORK)) / (WORK * 0.12)
        k = np.clip(np.minimum.outer(ramp, ramp), 0, 1)[..., None]
        v = v * k + np.roll(np.roll(v, WORK // 2, 0), WORK // 2, 1) * (1 - k)
    im = grade(Image.fromarray(np.uint8(np.clip(v, 0, 255))), bright, sat, tint)
    im = im.resize((SIZE, SIZE), Image.LANCZOS)
    v = np.asarray(im, np.float32)
    if mean is not None:
        flat = np.asarray(im.filter(ImageFilter.GaussianBlur(70)), np.float32)
        v = np.clip(v - 0.8 * (flat - flat.mean((0, 1))), 0, 255)
        v = np.clip(v * (np.array(mean) * 255 / v.mean((0, 1))), 0, 255)
    grey = v.mean(-1)
    low = np.asarray(Image.fromarray(np.uint8(grey)).filter(ImageFilter.GaussianBlur(24)), np.float32)
    height = np.clip(128 + (grey - low) * 2.2, 1, 255)
    return Image.fromarray(np.uint8(np.concatenate([v, height[..., None]], -1)), "RGBA")


BROWN, GREEN = (92, 74, 54), (96, 112, 52)


def curve(x0, y0, x1, y1, bow, n=14):
    pts = []
    for i in range(n + 1):
        t = i / n
        pts.append((x0 + (x1 - x0) * t + bow * math.sin(math.pi * t), y0 + (y1 - y0) * t))
    return pts


def spray(leaves, count, size, rng, spread=1.0, wood=BROWN, shades=(0.72, 1.12), hang=0.0, fruit=None, arms=6, reach=0.86):
    """A leafy branch end: a stem with side shoots, and leaves along all of them, the back ones darker."""
    card = Card()
    shoots = [curve(512, 1015, 512 + rng.uniform(-60, 60), 1015 - 1000 * reach, rng.uniform(-30, 30))]
    main = shoots[0]
    for i in range(arms):
        t = 0.18 + 0.62 * i / max(1, arms - 1)
        x, y = main[int(t * 14)]
        side = 1 if i % 2 else -1
        a = math.radians(rng.uniform(38, 62))
        length = 440 * spread * (1 - 0.55 * t) * rng.uniform(0.85, 1.1)
        shoots.append(curve(x, y, x + side * math.sin(a) * length, y - math.cos(a) * length + hang * length, side * 14))
    spots = []
    for s, shoot in enumerate(shoots):
        share = max(3, int(count * (0.30 if s == 0 else 0.70 / arms)))
        for i in range(share):
            t = (0.12 if s else 0.25) + (0.88 if s else 0.75) * (i + rng.random() * 0.6) / share
            k = min(int(t * 14), 13)
            (xa, ya), (xb, yb) = shoot[k], shoot[k + 1]
            along = math.degrees(math.atan2(xb - xa, -(yb - ya)))
            tip = i >= share - 1
            spots.append((rng.random(), xa, ya, along + (0 if tip else (1 if i % 2 else -1) * rng.uniform(35, 75)) + hang * 40 * (1 if xa > 512 else -1)))
    spots.sort()
    drawn = False
    for i, (z, x, y, angle) in enumerate(spots):
        if z > 0.45 and not drawn:
            for s, shoot in enumerate(shoots):
                card.stem(shoot, 13 if s == 0 else 8, wood)
            drawn = True
        leaf, foot = rng.choice(leaves)
        card.put(leaf, x, y, angle, size * rng.uniform(0.75, 1.15), squeeze=rng.uniform(0.62, 1.0), flip=rng.random() < 0.5,
                 foot=foot, shade=shades[0] + (shades[1] - shades[0]) * z)
    if fruit:
        d = ImageDraw.Draw(card.im)
        for _ in range(fruit[1]):
            _, x, y, _ = rng.choice(spots)
            r = fruit[2]
            y += r
            c = fruit[0]
            d.ellipse([x - r, y - r, x + r, y + r], fill=tuple(int(v * 0.7) for v in c) + (255,))
            d.ellipse([x - r * 0.85, y - r * 0.95, x + r * 0.7, y + r * 0.6], fill=c + (255,))
            d.ellipse([x - r * 0.5, y - r * 0.7, x - r * 0.05, y - r * 0.25], fill=tuple(min(255, v + 60) for v in c) + (255,))
    return card.im


def needles(card, shoot, rng, length, per, lean, tones, width=4):
    """Needles along a shoot, drawn: the scans have no pine shoot that stands clear of its neighbours."""
    d = ImageDraw.Draw(card.im)
    n = len(shoot) - 1
    for i in range(int(per * n)):
        t = i / (per * n)
        k = min(int(t * n), n - 1)
        f = t * n - k
        (xa, ya), (xb, yb) = shoot[k], shoot[k + 1]
        x, y = xa + (xb - xa) * f, ya + (yb - ya) * f
        along = math.atan2(xb - xa, -(yb - ya))
        a = along + (1 if i % 2 else -1) * math.radians(rng.uniform(*lean)) * (1 - 0.7 * t)
        reach = length * rng.uniform(0.7, 1.05)
        z = rng.random()
        tone = tuple(int(lo + (hi - lo) * z) for lo, hi in zip(*tones))
        bow = rng.uniform(-0.12, 0.12) * reach
        pts = []
        for q in range(5):
            u = q / 4
            pts.append((x + math.sin(a) * reach * u + math.cos(a) * bow * u * u, y - math.cos(a) * reach * u + math.sin(a) * bow * u * u))
        for q in range(4):
            shade = 0.72 + 0.32 * q / 3
            d.line([pts[q], pts[q + 1]], fill=tuple(int(c * shade) for c in tone) + (255,), width=max(2, int(width * (1.15 - 0.2 * q))))


def blade(card, x, y, angle, length, width, droop, tone, rng, notch=False):
    """One blade of grass or reed: a bowed strip with a lit side, a dark side and a pale foot."""
    d = ImageDraw.Draw(card.im)
    n = 16
    a = math.radians(angle)
    left, mid, right = [], [], []
    for i in range(n + 1):
        t = i / n
        lean = a + droop * t * t * (1 if angle >= 0 else -1)
        if i:
            x += math.sin(lean) * length / n
            y -= math.cos(lean) * length / n
        w = width * 0.5 * min(1, 0.55 + 2 * t) * (1 - t ** 2.4) + 0.6
        left.append((x - math.cos(lean) * w, y - math.sin(lean) * w))
        mid.append((x, y))
        right.append((x + math.cos(lean) * w, y + math.sin(lean) * w))
    for i in range(n):
        t = i / n
        foot = max(0, 1 - t * 5) * 0.35
        base = [c * (0.62 + 0.45 * t) * (1 - foot) + p * foot for c, p in zip(tone, (170, 160, 120))]
        for edge, gain in ((left, 1.10), (right, 0.86)):
            d.polygon([edge[i], mid[i], mid[i + 1], edge[i + 1]], fill=tuple(min(255, int(c * gain)) for c in base) + (255,))


def tuft(rng, n, wide, tall, width, droop, green, straw, dryness, foot=130):
    card = Card()
    order = sorted((rng.random(), rng.uniform(-1, 1)) for _ in range(n))
    for z, u in order:
        lo, hi = straw if rng.random() < dryness else green
        k = 0.25 + 0.75 * z * rng.uniform(0.7, 1)
        tone = [a + (b - a) * k for a, b in zip(lo, hi)]
        blade(card, 512 + u * foot, 1020, u * wide + rng.uniform(-5, 5), tall * rng.uniform(0.55, 1.0) * (1 - 0.15 * abs(u)),
              width * rng.uniform(0.7, 1.2), droop * rng.uniform(0.3, 1.2), tone, rng)
    return card


def build():
    rng = random.Random(11)
    out = {}

    # ---- needles ----
    fir = Leaves("fir_tree_01", "twig_diff", "twig_alpha")
    twigs = [grade(fir.cut(b), 1.30, 1.15, (0.86, 1.0, 0.74)) for b in ((320, 416, 652, 796), (652, 468, 972, 848), (668, 48, 956, 376), (196, 56, 424, 320))]
    feet = [0.53, 0.49, 0.53, 0.52]
    card = Card()
    spine = curve(512, 1015, 505, 150, 10)
    todo = []
    for i in range(20):
        t = 0.03 + 0.91 * i / 19
        x, y = spine[min(int(t * 14), 14)]
        y = 1015 - 865 * t
        length = 455 * (1 - 0.72 * t) * (0.62 + 0.38 * min(1, t / 0.18))
        for side in (-1, 1):
            todo.append((x, y, side * (66 - 26 * t) + rng.uniform(-7, 7), length * rng.uniform(0.86, 1.08), rng.uniform(0.80, 1.1)))
    todo.append((505, 235, 0, 230, 1.12))
    card.stem(spine, 15, (84, 62, 44))
    for x, y, angle, length, shade in todo:
        r = math.radians(angle)
        needles(card, curve(x, y, x + math.sin(r) * length * 0.86, y - math.cos(r) * length * 0.86, 0), rng, 62, 6, (35, 70),
                ((30, 44, 24), (72, 92, 48)))
    for x, y, angle, length, shade in todo:
        k = rng.randrange(len(twigs))
        card.put(twigs[k], x, y, angle, length, squeeze=0.85, flip=rng.random() < 0.5, foot=feet[k], shade=shade)
    out["spruce"] = finish(card.im)

    card = Card()
    tones = ((52, 72, 34), (126, 146, 74))
    shoots = []
    for i, (y0, a, l) in enumerate(((930, -88, 400), (930, 86, 400), (800, -70, 470), (790, 68, 470), (650, -52, 470), (640, 50, 470),
                                    (520, -30, 440), (510, 32, 440), (860, -40, 420), (850, 38, 420), (470, 2, 430))):
        r = math.radians(a + rng.uniform(-5, 5))
        shoots.append(curve(512, y0, 512 + math.sin(r) * l * 0.86, y0 - math.cos(r) * l * 0.86, rng.uniform(-18, 18)))
    card.stem(curve(512, 1018, 512, 430, 6), 20, (116, 82, 58))
    for shoot in shoots:
        card.stem(shoot, 11, (112, 84, 56))
        needles(card, shoot, rng, 150, 15, (22, 62), tones)
    out["pine"] = finish(card.im)

    # ---- leaves ----
    s1 = Leaves("shrub_01", "Diffuse", "Alpha")
    broad = [(grade(s1.cut(b), 0.92, 0.95, (1.02, 0.98, 0.80)), 0.6) for b in ((448, 0, 700, 412), (208, 420, 484, 824), (696, 404, 948, 788), (760, 132, 904, 356))]
    out["oak"] = finish(spray(broad, 74, 215, rng, 1.05, shades=(0.62, 1.06), arms=7))

    s3 = Leaves("shrub_03", "Diffuse", "Alpha")
    small = [(grade(s3.cut(b), 1.02, 0.90, (0.80, 1.02, 0.72)), 0.55) for b in ((324, 124, 524, 356), (32, 320, 320, 664), (488, 620, 768, 956), (432, 388, 604, 604))]
    out["beech"] = finish(spray(small, 120, 128, rng, 1.1, shades=(0.60, 1.08), arms=8))
    out["birch"] = finish(spray(small, 96, 92, rng, 1.0, wood=(74, 58, 52), shades=(0.72, 1.18), hang=0.35, arms=8))
    out["apple"] = finish(spray(small, 100, 132, rng, 1.05, shades=(0.62, 1.04), arms=7, fruit=((196, 62, 44), 9, 30)))

    isl = Leaves("island_tree_01", "leaves_diff", "leaves_alpha")
    glossy = [(grade(isl.cut(b), 1.25, 0.95, (0.90, 1.05, 0.90)), 0.6) for b in ((168, 20, 344, 400), (528, 52, 664, 372), (220, 592, 364, 1020), (432, 620, 576, 1020), (16, 644, 188, 1020))]
    out["jungle"] = finish(spray(glossy, 62, 300, rng, 1.0, shades=(0.55, 1.05), arms=6))

    s2 = Leaves("shrub_02", "Diffuse", "Alpha")
    lance = [(grade(s2.cut(b), 1.15, 1.35, (0.98, 1.06, 0.72)), f) for b, f in (((532, 328, 692, 880), 0.35), ((688, 420, 812, 836), 0.8), ((844, 372, 964, 832), 0.8))]
    out["willow"] = finish(spray(lance, 104, 235, rng, 0.85, shades=(0.66, 1.1), hang=0.55, arms=8))

    jac = Leaves("jacaranda_tree", "leaves_diff", "leaves_alpha")
    plume = [grade(jac.cut((164, 28, 1012, 480), base="left"), 1.25, 0.9, (1.0, 1.02, 0.85)), grade(jac.cut((252, 604, 1024, 1016), base="right"), 1.25, 0.9, (1.0, 1.02, 0.85))]
    card = Card()
    card.stem(curve(512, 1015, 512, 420, 12), 14, BROWN)
    for i, (y, a, l) in enumerate(((900, -72, 480), (880, 70, 480), (760, -52, 520), (730, 50, 520), (600, -30, 520), (580, 28, 520), (470, 0, 440))):
        card.put(plume[i % 2], 512, y, a + rng.uniform(-6, 6), l, squeeze=1.0, flip=rng.random() < 0.5, foot=0.5, shade=0.8 + 0.05 * i)
    out["feather"] = finish(card.im)

    pac = Leaves("pachira_aquatica_01", "leaves_diff", "leaves_alpha")
    palmate = [grade(pac.cut(b), 1.25, 0.92) for b in ((44, 48, 472, 548), (20, 472, 480, 1008))]
    card = Card()
    for i, (x, y, a, l) in enumerate(((512, 900, -62, 430), (512, 880, 64, 430), (470, 700, -34, 450), (560, 690, 36, 450), (512, 560, 4, 470), (512, 850, 8, 330))):
        card.stem(curve(512, 1015, x, y - 40, 8), 9, GREEN)
        card.put(palmate[i % 2], x, y, a, l, flip=rng.random() < 0.5, foot=0.62, shade=0.70 + 0.08 * i)
    out["broadleaf"] = finish(card.im)

    # ---- blades ----
    green, straw = ((58, 78, 28), (142, 158, 72)), ((132, 116, 72), (196, 178, 122))
    card = Card()
    n = 54
    for i in range(n):
        t = 0.10 + 0.88 * i / (n - 1)
        length = 440 * math.sin(math.pi * min(1, 0.16 + 0.80 * t)) ** 0.7 * (1 - 0.25 * t)
        for side_ in (-1, 1):
            z = rng.random()
            blade(card, 512, 1010 - 900 * t, side_ * (72 - 46 * t) + rng.uniform(-3, 3), max(length, 90) * rng.uniform(0.9, 1.04), 19, 0.35 * rng.random(),
                  [a + (b - a) * z for a, b in zip((52, 76, 30), (116, 144, 62))], rng)
    card.stem([(512, 1015), (512, 500), (512, 90)], 14, (150, 142, 84))
    out["palm"] = finish(card.im)

    # Rooted all along the foot of the picture: sheets of it stand among each other in a sward, and with
    # the blades fanning out from one point each sheet hung in the air on both sides of it.
    out["grass"] = finish(tuft(rng, 120, 44, 930, 15, 0.95, green, straw, 0.12, 95).im)
    out["sedge"] = finish(tuft(rng, 150, 62, 860, 13, 1.1, ((66, 84, 34), (146, 154, 78)), straw, 0.24, 110).im)
    out["reed"] = finish(tuft(rng, 42, 13, 1010, 30, 0.25, ((56, 80, 34), (134, 156, 78)), straw, 0.20, 230).im)
    c = tuft(rng, 34, 13, 930, 32, 0.22, ((48, 78, 36), (118, 150, 76)), straw, 0.12, 200)
    d = ImageDraw.Draw(c.im)
    for foot, x, top in ((440, 380, 110), (508, 505, 50), (590, 650, 160)):
        d.line([(foot, 1018), (x, top)], fill=(150, 150, 84, 255), width=10)
        for k in range(170):
            y = top + 50 + k
            w = 19 * min(1, k / 14, (170 - k) / 14)
            f = x + (foot - x) * (y - top) / (1018 - top)
            for dx in range(-int(w), int(w) + 1):
                v = 1.15 - 0.5 * abs(dx + 5) / 20 + rng.uniform(-0.09, 0.09)
                c.im.putpixel((int(f) + dx, y), (int(108 * v), int(68 * v), int(38 * v), 255))
    out["cattail"] = finish(c.im)

    fern = fetch("fern_02", "Diffuse" if "Diffuse" in keys("fern_02") else "diff").convert("RGB").resize((1024, 1024)).convert("RGBA")
    fern.putalpha(fetch("fern_02", "Alpha" if "Alpha" in keys("fern_02") else "alpha").convert("L").resize((1024, 1024)))
    frond = grade(fern.crop((92, 116, 240, 940)), 1.05, 0.95, (0.95, 1.0, 0.85))
    pinna = grade(fern.crop((524, 524, 644, 960)), 1.0, 0.95, (0.92, 1.0, 0.85))
    card = Card()
    for i in range(24):                 # bracken: each side leaf is itself a small frond
        t = 0.10 + 0.84 * i / 23
        length = 440 * (1 - t) ** 0.75 * min(1, 0.45 + t * 4)
        for side_ in (-1, 1):
            card.put(pinna, 512, 1005 - 900 * t, side_ * (76 - 34 * t) + rng.uniform(-4, 4), max(length, 60), squeeze=1.0, foot=0.5, flip=side_ < 0, shade=0.78 + 0.34 * rng.random())
    card.put(pinna, 512, 190, 0, 175, squeeze=1.1)
    card.stem([(512, 1018), (512, 520), (512, 100)], 11, (128, 122, 62))
    out["fern"] = finish(card.im)

    weed = Leaves("weed_plant_02", "Diffuse", "Alpha")
    docks = [grade(weed.cut(b, base="right"), 1.45, 0.95) for b in ((348, 780, 990, 1020), (272, 312, 700, 472))]
    card = Card()
    for i, a in enumerate((-70, 66, -48, 44, -26, 22, 0)):
        r = math.radians(a)
        card.put(docks[i % 2], 512, 1015, a, 480 + 60 * i, squeeze=1.0, foot=0.5, flip=i % 2 == 0, shade=0.66 + 0.07 * i)
    out["herb"] = finish(card.im)

    # ---- small stuff and bare wood ----
    sprig = [(grade(fir.cut(b), 1.6, 0.75, (0.98, 1.0, 0.86)), f) for b, f in (((508, 268, 640, 408), 0.35), ((556, 104, 604, 232), 0.5), ((400, 296, 468, 392), 0.6))]
    out["heath"] = finish(spray(sprig, 120, 190, rng, 1.15, wood=(98, 78, 60), shades=(0.6, 1.1), arms=9))

    bare = Leaves("wild_rooibos_bush", "Diffuse", "Alpha")
    limb = [grade(bare.cut((24, 388, 256, 1004), base="top"), 1.0, 0.7), grade(bare.cut((284, 504, 472, 1008)), 1.0, 0.7), grade(bare.cut((488, 680, 592, 1008)), 1.0, 0.7)]
    card = Card()
    for x, y, a, h, k in ((512, 1018, 0, 900, 1), (500, 900, -38, 620, 0), (520, 860, 36, 600, 1), (510, 640, -30, 460, 2), (515, 600, 34, 480, 0), (512, 760, 62, 420, 2), (505, 800, -64, 420, 2)):
        card.put(limb[k], x, y, a, h, squeeze=1.1, foot=(0.05 if k == 1 else 0.5), flip=a < 0)
    card.stem(curve(512, 1018, 512, 560, 6), 15, (104, 90, 78))
    out["twig"] = finish(card.im)

    # ---- barks, stone, cut wood ----
    out["bark_conifer"] = solid(fetch("fir_tree_01", "bark_diff"), sat=1.0, mean=(0.40, 0.33, 0.27))
    out["bark_pine"] = solid(fetch("pine_tree_01", "bark_diff"), sat=1.2, mean=(0.52, 0.35, 0.24))
    out["bark_broad"] = solid(bare.rgb.crop((672, 300, 1012, 640)), mean=(0.42, 0.37, 0.31))
    old = solid(fetch("tree_small_02", "Diffuse").crop((380, 40, 980, 640)), sat=0.25, mean=(0.5, 0.49, 0.47))
    v = np.asarray(old, np.float32).copy()
    v[..., :3] = np.clip(200 + (v[..., :3] - 122) * 0.45, 0, 255)
    marks = Image.new("L", (SIZE, SIZE), 0)
    d = ImageDraw.Draw(marks)
    for _ in range(95):                 # birch: dark scars lying across the trunk
        x, y, w = rng.uniform(0, SIZE), rng.uniform(0, SIZE), rng.uniform(8, 70)
        h = rng.uniform(1, 3) if rng.random() < 0.85 else rng.uniform(6, 14)
        for ox in (-SIZE, 0, SIZE):
            d.ellipse([x + ox - w / 2, y - h, x + ox + w / 2, y + h], fill=230)
    k = np.asarray(marks.filter(ImageFilter.GaussianBlur(0.8)), np.float32)[..., None] / 255
    v[..., :3] = v[..., :3] * (1 - k) + np.array([52, 46, 42]) * k
    v[..., 3:4] = v[..., 3:4] * (1 - 0.6 * k)
    out["bark_birch"] = Image.fromarray(np.uint8(v), "RGBA")
    out["bark_dead"] = solid(fetch("dead_tree_trunk_02", "Diffuse"), sat=0.45, mean=(0.50, 0.46, 0.41))
    out["stone"] = solid(fetch("rock_boulder_dry", "diff" if "diff" in keys("rock_boulder_dry") else "Diffuse"), sat=0.35, mean=(0.5, 0.5, 0.5), tile=False)

    yy, xx = np.mgrid[0:SIZE, 0:SIZE] / SIZE - 0.5
    r = np.hypot(xx, yy) * 2 + 0.03 * np.sin(np.arctan2(yy, xx) * 3) + 0.015 * np.sin(np.arctan2(yy, xx) * 7 + 1)
    ring = 0.5 + 0.5 * np.sin(r * 95 + 2 * np.sin(r * 11))
    crack = np.clip(1 - np.abs(np.sin(np.arctan2(yy, xx) * 4 + 0.6)) * 26 * np.maximum(r, 0.05), 0, 1)
    tone = (0.80 + 0.20 * ring - 0.35 * crack)[..., None] * np.array([0.68, 0.55, 0.38]) * 255
    tone = np.where(r[..., None] > 0.93, np.array([82, 66, 50]), tone)
    noise = np.random.default_rng(3).normal(0, 5, (SIZE, SIZE, 1))
    out["cut"] = Image.fromarray(np.uint8(np.clip(np.concatenate([tone + noise, 128 + 60 * (ring - crack)[..., None]], -1), 0, 255)), "RGBA")
    return out


def keys(asset):
    CACHE.mkdir(parents=True, exist_ok=True)
    listing = CACHE / f"{asset}.json"
    if not listing.exists():
        listing.write_bytes(get("https://api.polyhaven.com/files/" + asset))
    return json.loads(listing.read_text())


if __name__ == "__main__":
    made = build()
    OUT.mkdir(parents=True, exist_ok=True)
    for name, im in made.items():
        im.save(OUT / f"{name}.webp", quality=86, alpha_quality=90, method=6, exact=True)
    total = sum((OUT / f"{n}.webp").stat().st_size for n in made)
    print(f"{len(made)} materials, {total / 1024:.0f} KB")
    if len(sys.argv) > 1:
        n = len(made)
        sheet = Image.new("RGB", (6 * 330, (n + 5) // 6 * 330), (120, 120, 160))
        for i, (name, im) in enumerate(made.items()):
            t = im.resize((324, 324))
            opaque = name.startswith("bark") or name in ("stone", "cut")
            sheet.paste(t.convert("RGB"), (i % 6 * 330, i // 6 * 330), None if opaque else t.getchannel("A"))
            ImageDraw.Draw(sheet).text((i % 6 * 330 + 4, i // 6 * 330 + 4), name, fill=(255, 255, 0))
        sheet.save(sys.argv[1])
