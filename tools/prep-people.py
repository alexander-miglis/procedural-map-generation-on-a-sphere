"""
Makes assets/people: the bodies, faces, hair and clothes of the people one can walk up to.

Why this exists: the crowd of the medieval world is a kit of tubes and boxes, which is all one sees of a crowd. Somebody
one stands in front of needs a face, skin, hair, and cloth that hangs. Nobody here has modelled any of that: the
bodies come from MakeHuman's data, and the clothes, which no free set has for the Middle Ages, are cut and draped by
this script. It runs once, offline; its results are in git.

    python tools/prep-people.py [--cache=DIR] [step ...]

    wear [name ...]   cut and drape the garments (all, or those named): some seconds each, kept in the cache
    pictures          skins, hair, brows, folds and fabrics as WebP
    pack              people.bin, manifest.json, and what everything weighs
    look [name ...]   pictures of garments on their bodies in the cache, to judge them by

With no step it does all but the last. Python packages: numpy scipy pillow numba meshoptimizer.

What comes from where (all CC0, fetched into the cache the first time; see assets/README.md):

  MakeHuman's data   the base mesh, its skeleton and weights, and the morph targets, from which eleven bodies are mixed
                     and every person's own face; and out of the "system assets" pack skins, hair, eyes, brows and lashes.
                     MakeHuman's program is under another licence and none of it is used.
  Poly Haven         wool, linen, leather, fleece, damask and sacking, photographed.
  this script        everything that is worn, beards and cropped hair, mail, quilting, straw and steel.

How it hangs together:

  bodies     All bodies are the same mesh with its corners elsewhere. So whatever is known of one corner (its bones, what is
             worn over it) is known for all of them.
  garments   Cut from the body's own faces with a skirt added, or laid out round the head or the shoulders, then let fall on
             the body as cloth twice as fine as what is kept. The difference goes into a picture of folds. The result is
             carried over to the other bodies of that sex. Every face knows which piece it belongs to (left, right, an
             eighth of a sleeve, a row of the skirt), so the app can cut the same tunic at the knee or the ankle, roll up its
             sleeves, or make its halves two colours.
  heads      Whatever sits on a head hangs on corners of the face, three to a place, because faces differ. Of the base
             mesh only those corners are kept that a face or something on it uses ("anchors"), with the morphs over them.
  people.bin "PPL1", then deflated: a length, a JSON table of the arrays, the arrays. PersonAssets.cs reads it.
"""

import json
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import people_base as mh                                                                         # noqa: E402
import people_wear as wear                                                                       # noqa: E402
from people_base import BONE, BONES, CACHE, four                                                 # noqa: E402
from people_cloth import edges, look, normals, triangles                                         # noqa: E402
from people_wear import Cloth, Model                                                             # noqa: E402

OUT = HERE.parent / "assets" / "people"
MADE = CACHE / "made"
MEN, WOMEN = ["man", "lean", "strong", "stout", "oldman", "boy"], ["woman", "slim", "matron", "oldwoman", "girl"]

# ---------------------------------------------------------------- the wardrobe


def turned_up(v, a, rows):
    """A brim that is turned up at one side and dips in front."""
    lift = np.clip((rows - 3) / 4, 0, 1)
    v[..., 1] += lift[None] * (0.045 * np.clip(np.sin(a - 0.4), 0, 1) ** 1.5 - 0.012 * np.cos(a))[:, None]
    return v


def slouched(v, a, rows):
    """An old hat: the brim is not level any more."""
    lift = np.clip((rows - 3) / 4, 0, 1)
    v[..., 1] += lift[None] * (0.016 * np.sin(2 * a + 0.6) + 0.010 * np.sin(3 * a))[:, None]
    v[..., 1] -= (0.012 * np.clip(1 - rows / 3, 0, 1))[None] * (1 + np.cos(a - 0.5))[:, None]
    return v


def squared(v, a, rows, by=0.14, ridges=0.0):
    """A cap with corners."""
    m = v[:, -1:, [0, 2]].mean(0, keepdims=True)
    k = 1 + by * np.abs(np.sin(2 * a)) ** 2 * 1.0
    up = np.clip(1 - rows / 5, 0, 1) * (rows > 0)
    v[..., [0, 2]] = m + (v[..., [0, 2]] - m) * (1 + (k - 1)[:, None] * up[None])[..., None]
    v[..., 1] += ridges * (np.abs(np.sin(2 * a)) ** 6)[:, None] * ((rows > 0) & (rows < 4))[None]
    return v


def flopped(v, a, rows):
    """A soft crown that has fallen to one side."""
    up = np.clip(1 - rows / 6, 0, 1)
    v[..., 0] += up[None] * 0.030
    v[..., 1] -= up[None] * (0.022 * (1 + np.sin(a)))[:, None]
    return v


def ring(e, h, r, n=7, start=np.pi * 0.5, turn=1.6 * np.pi):
    """The outline of a roll of cloth."""
    return [(1, e + r * np.cos(start - t), h + r * np.sin(start - t)) for t in np.linspace(0, turn, n)]


# (how much of the head's width, metres more, height over the band)
HATS = {
    "straw": dict(profile=[(0, 0, .105), (.45, 0, .103), (.8, 0, .085), (.97, 0, .05), (1, .002, .004), (1, .004, -.004), (1, .05, -.012), (1, .10, -.022), (1, .14, -.034),
                           (1, .141, -.041), (1, .10, -.035), (1, .02, -.020)], bend=lambda v, a, r: slouched(v, a, r)),
    "felt": dict(profile=[(0, 0, .095), (.5, 0, .092), (.85, 0, .07), (1, .004, .03), (1, .004, .0), (1, .03, -.008), (1, .07, -.010), (1, .085, -.006), (1, .086, -.010),
                          (1, .05, -.014), (1, .0, -.008)], bend=slouched),
    "feathered": dict(profile=[(0, 0, .090), (.5, 0, .088), (.85, 0, .068), (1, .004, .03), (1, .004, .0), (1, .025, -.004), (1, .05, -.002), (1, .058, .004), (1, .058, -.001),
                               (1, .03, -.008), (1, .0, -.006)], bend=turned_up),
    "cap": dict(profile=[(0, 0, .072), (.6, 0, .070), (.95, .004, .052), (1.02, .010, .030), (1, .012, .024), (1, .015, .012), (1, .013, -.006), (1, .003, -.010), (1, -.002, .0)]),
    "knitted": dict(profile=[(0, 0, .118), (.35, 0, .110), (.7, 0, .085), (.93, .002, .048), (1, .004, .022), (1, .011, .020), (1, .014, .006), (1, .012, -.010), (1, .002, -.012)],
                    bend=flopped),
    "chaperon": dict(profile=[(0, 0, .058), (.5, .010, .066), (.85, .018, .060), (1, .020, .046)] + ring(.016, .020, .027)),
    "baker": dict(profile=[(0, 0, .092), (.5, 0, .098), (.95, .010, .088), (1.1, .018, .062), (1.05, .012, .036), (1, .005, .022), (1, .005, .010), (1, .004, -.012), (1, -.001, -.012)],
                  bend=flopped),
    "scholar": dict(profile=[(0, 0, .076), (.6, 0, .075), (1.0, .012, .072), (1.08, .018, .064), (1.0, .010, .044), (1, .004, .020), (1, .004, -.010), (1, -.001, -.010)],
                    bend=lambda v, a, r: squared(v, a, r, 0.17)),
    "biretta": dict(profile=[(0, 0, .090), (.5, 0, .092), (.92, .004, .100), (.98, .008, .094), (.99, .004, .050), (1, .004, .010), (1, .004, -.008), (1, -.001, -.008)],
                    bend=lambda v, a, r: squared(v, a, r, 0.10, 0.018)),
    "hennin": dict(profile=[(0, 0, .390), (.10, 0, .385), (.33, 0, .270), (.62, 0, .130), (.90, 0, .010), (.99, .002, -.030), (1.0, .003, -.060), (1.0, .0, -.062)], tilt=-0.62, band=1.672, ease=.010),
    "circlet": dict(profile=[(1, -.001, .013), (1, .004, .012), (1, .005, 0), (1, .004, -.012), (1, -.001, -.013)], band=1.662),
    "skullcap": dict(profile=[(0, 0, .098), (.35, 0, .093), (.65, 0, .076), (.88, .001, .046), (1, .003, .010), (1, .004, -.018), (1, .001, -.020)], ease=.010, band=1.65),
    "kettle": dict(profile=[(0, 0, .125), (.3, 0, .122), (.6, 0, .105), (.85, 0, .07), (.98, .004, .03), (1, .008, .0), (1, .012, -.004), (1, .04, -.018), (1, .068, -.034),
                            (1, .069, -.038), (1, .04, -.024), (1, .004, -.010)], ease=.012),
    "nasal": dict(profile=[(0, 0, .160), (.12, 0, .150), (.42, 0, .110), (.72, 0, .066), (.93, .001, .024), (1, .003, .006), (1, .006, .004), (1, .006, -.018), (1, .001, -.020)], ease=.012),
    "greathelm": dict(profile=[(0, 0, .098), (.72, .0, .096), (.90, .006, .087), (.98, .016, .060), (1, .026, .0), (1, .030, -.055), (1, .030, -.120), (1, .024, -.185), (1, .020, -.186)],
                      ease=.014),
}


def plate(hat, a0, a1, h0, h1, off, n=9, band=1.655, ease=0.014, on=HATS["greathelm"]["profile"]):
    """A strip that lies on the great helm: its slit, and the cross over it."""
    m = Model.of(hat, "man")
    _, h, e = np.array(on).T[[0, 2, 1]]
    f = np.array(on)[:, 0]
    o = np.argsort(h)
    ys = np.linspace(h1, h0, max(2, int(abs(h1 - h0) / 0.03) + 2))
    prof = [(np.interp(y, h[o], f[o]), np.interp(y, h[o], e[o]) + off, y) for y in ys]
    c, v = wear.lathe(m, prof, band=band, ease=ease, n=96)
    a = (np.arange(96) - 48) / 96 * 2 * np.pi
    i = c.quads[:, 0] // len(prof)
    keep = (a[i] >= a0 - 1e-6) & (a[i] < a1 - 1e-6)
    used, inverse = np.unique(c.quads[keep], return_inverse=True)
    out = Cloth(v[used], inverse.reshape(-1, 4), c.uv, c.metres, c.uvq[keep], c.w[used], c.hang[used])
    out.open = np.ones(len(used))
    return out, out.v


def joined(*parts):
    """Several things as one."""
    v = u = 0
    out = []
    for c, x in parts:
        out.append((x, c.quads + v, c.uv, c.metres, c.uvq + u, c.w, c.hang, np.broadcast_to(c.piece, len(c.quads)), c.open))
        v += len(x); u += len(c.uv)
    x, q, uv, me, t, w, h, p, o = (np.concatenate(z) for z in zip(*out))
    c = Cloth(x, q, uv, me, t, w, h, p)
    c.open = o
    return c, x


def lump(at, half, n=2.6, across=12, down=8, bone="hips", flat=None):
    """A rounded box: a purse, a buckle."""
    a, b = np.meshgrid(np.arange(across) / across * 2 * np.pi, np.linspace(0, np.pi, down), indexing="ij")
    p = np.stack([np.sin(b) * np.sin(a), np.cos(b), np.sin(b) * np.cos(a)], -1)
    p = p / (np.abs(p) ** n).sum(-1, keepdims=True) ** (1 / n)
    v = (p * half + at).reshape(-1, 3)
    i, j = (z.ravel() for z in np.meshgrid(np.arange(across), np.arange(down - 1), indexing="ij"))
    s = lambda x, y: (x % across) * down + y
    q = np.stack([s(i, j), s(i, j + 1), s(i + 1, j + 1), s(i + 1, j)], 1)
    uv = np.stack([np.repeat(np.arange(across + 1) / across, down), np.tile(1 - np.arange(down) / (down - 1), across + 1)], 1)
    t = np.stack([i * down + j, i * down + j + 1, (i + 1) * down + j + 1, (i + 1) * down + j], 1)
    w = np.zeros((len(v), len(BONES))); w[:, BONE[bone]] = 1
    c = Cloth(v, q, uv, uv * [half[0] * 5, half[1] * 2], t, w, np.zeros(len(v)))
    c.open = np.full(len(v), 0.9)
    return c, v


def kept(name):
    """A garment made before: what is needed of it to dress somebody over it."""
    z = np.load(MADE / (name + ".npz"))
    c = Cloth(z["x"], z["quads"], z["uv"], z["metres"], z["uvq"], z["w"], z["hang"], z["piece"])
    c.open, c.waist = z["open"], float(z["waist"])
    return c, z["x"]


def under(name):
    c, x = kept(name)
    return c.w, x, triangles(c.quads)


def belts(base, body, garment, **k):
    """A belt, its buckle and the end that hangs down, and a cord with two ends."""
    c, x = kept(garment)
    m = Model.of(base, body)
    if k.get("round_"):
        b = wear.belt(c, x, c.waist, thick=0.0055, off=0.001, round_=True)
        ends = [wear.hung_strip(c, x, (sx * m.k, c.waist, 0), l * m.k, 0.010, 0.008, rows=8) for sx, l in ((0.028, 0.42), (0.052, 0.34))]
        return (*joined(b, *ends), None)
    b = wear.belt(c, x, c.waist)
    f = wear.front(x, c.quads)
    end = wear.hung_strip(c, x, (0.035 * m.k, c.waist, 0), 0.24 * m.k, 0.026, 0.003, rows=7)
    end[0].piece = np.ones(len(end[0].quads), int)
    buckle = lump(np.array([0.004 * m.k, c.waist, b[1][:, 2].max() + 0.002]), np.array([0.019, 0.022, 0.0045]), 5, 10, 6)
    buckle[0].piece = np.full(len(buckle[0].quads), 2)
    return (*joined(b, end, buckle), None)


def tied(m, garment, **k):
    """An apron with what holds it: strings round the waist, and a loop round the neck for the bib."""
    c, x = kept(garment)
    a, v, picture = wear.apron(m, c, x, **k)
    top = v[:, 1].max()
    row = v[v[:, 1] > top - .004]
    l, r = row[row[:, 0].argmax()], row[row[:, 0].argmin()]
    neck = m.joint("neck01")
    s = .066 * m.k
    loop = wear.laid(c, x, [l + [-.008, -.006, 0], [s * 1.15, 1.40 * m.k, l[2] - .03], [s, 1.50 * m.k, neck[2] + .02], [s * .85, 1.47 * m.k, neck[2] - .06], [0, 1.455 * m.k, neck[2] - .10],
                            [-s * .85, 1.47 * m.k, neck[2] - .06], [-s, 1.50 * m.k, neck[2] + .02], [-s * 1.15, 1.40 * m.k, r[2] - .03], r + [.008, -.006, 0]], .020 * m.k, off=.005)
    strings = wear.belt(c, x, c.waist - .010, height=.020, thick=.003, off=.003)
    loop[0].piece = np.full(len(loop[0].quads), 3)
    strings[0].piece = np.full(len(strings[0].quads), 2)
    # Only the cloth has folds of its own: what is tied goes by a corner of the picture where there are none.
    for t in (loop[0], strings[0]): t.uv = np.full_like(t.uv, .5) * [1, 0] + [0, .004]
    return (*joined((a, v), strings, loop), picture)


def stole(m, garment):
    """Round the neck and down in front on both sides."""
    c, x = kept(garment)
    f = wear.front(x, c.quads)
    neck = m.joint("neck01")
    s = .070 * m.k
    down = [[s, y * m.k, f(s, y * m.k)] for y in (.52, .62, .72, .82, .92, 1.0, 1.1, 1.2, 1.3, 1.38)]
    over = [[s * 1.05, 1.49 * m.k, neck[2] + .02], [s * .9, 1.47 * m.k, neck[2] - .06], [0, 1.45 * m.k, neck[2] - .10]]
    half = down + over
    path = half + [[-p[0], p[1], p[2]] for p in half[-2::-1]]
    return (*wear.laid(c, x, path, .062 * m.k, off=.006, n=110, hangs=c.waist + .02), None)


def purse(base, body, garment):
    c, x = kept(garment)
    m = Model.of(base, body)
    f = wear.front(x, c.quads)
    at = np.array([-0.105 * m.k, c.waist - 0.085 * m.k, 0])
    at[2] = f(at[0], c.waist - 0.10 * m.k) + 0.022
    bag = lump(at, np.array([0.055, 0.068, 0.028]) * m.k, 2.8)
    flap = lump(at + [0, 0.030 * m.k, 0.003], np.array([0.057, 0.042, 0.029]) * m.k, 3.5)
    flap[0].piece = np.ones(len(flap[0].quads), int)
    return (*joined(bag, flap), None)


def feather(base):
    """A pheasant's tail in the hat of a bard: a blade of two strips, its picture is drawn below."""
    m = Model.of(base, "man")
    n = 9
    t = np.linspace(0, 1, n)
    head = m.joint("head")
    line = np.stack([0.088 + 0.02 * np.sin(t * 2), 1.66 * m.k + 0.10 * np.sin(t * 2.0), head[2] + 0.02 - 0.34 * t], 1)
    wide = 0.034 * np.sin(np.pi * np.clip(t * 0.86 + 0.10, 0, 1)) ** 0.7
    v = np.concatenate([line + np.array([0.25, 1.0, 0.1]) * s * wide[:, None] for s in (-1, 0, 1)])
    i = np.arange(n - 1)
    q = np.concatenate([np.stack([a * n + i, a * n + i + 1, (a + 1) * n + i + 1, (a + 1) * n + i], 1) for a in (0, 1)])
    uv = np.concatenate([np.stack([np.full(n, s), 1 - t], 1) for s in (0.02, 0.5, 0.98)])
    w = np.zeros((len(v), len(BONES))); w[:, BONE["head"]] = 1
    c = Cloth(v, q, uv, uv * 0.1, q, w, np.zeros(len(v)))
    c.open = np.ones(len(v))
    return c, v, None


def coif(base):
    """Linen that covers the hair and the ears, with strings under the chin."""
    m = Model.of(base, "man")
    c, x, picture = wear.over_head(m, ease=.009, window=1.12, low=1.525, nape=1.60, rows=4, slope=2.5, spare=1.03, wave=.002)
    skin = m.v[: m.base.skin] + m.pressed()[: m.base.skin]
    body_ = Cloth(skin, m.skin, np.zeros((1, 2)), np.zeros((1, 2)), m.skin * 0, m.w[: m.base.skin], np.zeros(len(skin)))
    eye = m.base.joint(m.v, "eye.L____head")
    front = x[:, 2] > eye[2] - .10 * m.k
    strings = []
    for s in (1, -1):
        low = x[front & (x[:, 0] * s > .03)]
        corner = low[low[:, 1].argmin()] + [0, .006, 0]
        strings.append(wear.laid(body_, skin, [corner, [s * .050 * m.k, 1.50 * m.k, eye[2] - .045 * m.k], [s * .020 * m.k, m.chin - .012, eye[2] - .020 * m.k], [-s * .004, m.chin - .014, eye[2] - .012 * m.k]], .011 * m.k, off=.003, n=16))
        strings[-1][0].piece = np.ones(len(strings[-1][0].quads), int)
    for t, _ in strings: t.uv = np.full_like(t.uv, .5) * [1, 0] + [0, .004]
    return (*joined((c, x), *strings), picture)


def kerchief(base):
    """A cloth folded over the brow and knotted behind, with hair gathered under it."""
    m = Model.of(base, "woman")
    c, x, picture = wear.over_head(m, ease=.022, window=1.32, brow=1.652, nape=1.60, low=lambda a: 1.525 - .05 * (1 - np.cos(a)) / 2, rows=5, slope=.9, spare=1.16, seed=2, wave=.006)
    # The hair is wound up at the back of the head: that is where it stands off the most.
    eye = m.base.joint(m.v, "eye.L____head")
    at = np.array([0, eye[1] - .010 * m.k, eye[2] - .175 * m.k])
    d = (x - at) / (np.array([.075, .070, .075]) * m.k)
    x = x + np.array([0, .10, -1.0]) * (.040 * m.k * np.exp(-(d ** 2).sum(1)))[:, None]
    y = eye[1] - .070 * m.k
    behind = x[(np.abs(x[:, 1] - y) < .02) & (np.abs(x[:, 0]) < .05)]
    z = behind[:, 2].min() if len(behind) else eye[2] - .17
    knot = lump(np.array([0, y, z - .004]), np.array([.020, .015, .014]), 2.4, 10, 6, "head")
    ends = []
    for s, l in ((1, .13), (-1, .10)):
        t = np.linspace(0, 1, 7)
        line = np.stack([s * (.008 + .030 * t), y - l * t, z - .012 - .010 * np.sin(np.pi * t) + .012 * t], 1)
        e = wear.ribbon(c, x, line, np.tile([0, .1, -1.0], (7, 1)), .040, thick=.0015)
        v = e[1].reshape(7, 4, 3)
        mid = v.mean(1, keepdims=True)
        v = (mid + (v - mid) * np.interp(t, [0, .3, .85, 1], [.35, .9, 1.0, .75])[:, None, None]).reshape(-1, 3)
        e[0].w[:] = 0; e[0].w[:, BONE["head"]] = 1
        ends.append((e[0], v))
    for t in (knot[0], ends[0][0], ends[1][0]): t.uv = np.full_like(t.uv, .5) * [1, 0] + [0, .004]
    return (*joined((c, x), knot, *ends), picture)


def bascinet(base):
    """A pointed helmet down to the nape, its face open."""
    m = Model.of(base, "man")
    c, x, _ = wear.over_head(m, ease=.016, window=1.0, low=1.515, nape=1.60, rows=4, slope=1.2, spare=1.0, steps=0, clear=.012)
    head = m.joint("head")
    r = np.hypot(x[:, 0], x[:, 2] - head[2] + 0.04)
    x = x + np.array([0, 1, -0.25]) * (0.060 * np.exp(-(r / 0.045) ** 2))[:, None]
    return c, x, None


# name: (the body it is cut to, whether it sits on a face, how it is made)
def wardrobe(base):
    M = lambda n: Model.of(base, n)
    made = {
        # Worn on the body.
        "tunic.m": ("man", False, lambda: wear.coat(M("man"))),
        "tunic.w": ("woman", False, lambda: wear.coat(M("woman"), waist=1.055, hem=.04, neck=1.425, tilt=.75, bow=3, ease=.010, flare=.17, longer=1.12, spare=.02, seed=4, hips=.03)),
        "robe.m": ("man", False, lambda: wear.coat(M("man"), hem=.05, wide=.07, ease=.03, flare=.15, seed=5, longer=1.05)),
        "robe.w": ("woman", False, lambda: wear.coat(M("woman"), waist=1.055, hem=.03, neck=1.43, wide=.06, ease=.02, flare=.19, seed=6, longer=1.05)),
        "mail": ("man", False, lambda: wear.coat(M("man"), hem=.36, rows=10, neck=1.47, ease=.016, flare=.04, longer=1.06, fold=.5, seed=7, spare=.05, stiff=.3)),
        "surcoat": ("man", False, lambda: wear.coat(M("man"), hem=.30, rows=11, neck=1.45, sleeve=0, ease=.026, flare=.11, hips=.022, seed=8)),
        "jack": ("man", False, lambda: wear.coat(M("man"), hem=.46, rows=9, neck=1.48, ease=.024, hips=.02, flare=.05, longer=1.05, fold=.3, stiff=12, seed=9, spare=0)),
        "hose": ("man", False, lambda: wear.suit(M("man"), .07, 1.04, .003, 0, lambda p, d: 1 + .07 * d[:, 1] ** 2, 100)),
        "boots": ("man", False, lambda: wear.suit(M("man"), 0, .40, .006, 6, lambda p, d: 1 + .10 * d[:, 1] ** 2 * (p[:, 1] > .07) * (p[:, 1] < .36), 120, True)),
        "shoes": ("man", False, lambda: wear.suit(M("man"), 0, .115, .005, 8, sole=True)),
        "mantle.m": ("man", False, lambda: wear.over_shoulders(M("man"), low=1.13, under=under("tunic.m"))),
        "mantle.w": ("woman", False, lambda: wear.over_shoulders(M("woman"), low=1.13, under=under("tunic.w"), seed=2)),
        "cloak.m": ("man", False, lambda: wear.over_shoulders(M("man"), low=.22, opening=.55, rows=20, n=56, ease=.05, flare=.16, arms=False, wave=.045, steps=260, under=under("robe.m"))),
        "cloak.w": ("woman", False, lambda: wear.over_shoulders(M("woman"), low=.12, opening=.60, rows=20, n=56, ease=.045, flare=.20, arms=False, wave=.045, steps=260, under=under("robe.w"), seed=3)),
        "apron.m": ("man", False, lambda: tied(M("man"), "tunic.m")),
        "apron.w": ("woman", False, lambda: tied(M("woman"), "tunic.w", low=.30)),
        "strap.m": ("man", False, lambda: (*wear.strap(M("man"), *kept("robe.m")), None)), "strap.w": ("woman", False, lambda: (*wear.strap(M("woman"), *kept("robe.w")), None)),
        "stole.m": ("man", False, lambda: stole(M("man"), "robe.m")), "stole.w": ("woman", False, lambda: stole(M("woman"), "robe.w")),
        "belt.m": ("man", False, lambda: belts(base, "man", "tunic.m")), "belt.w": ("woman", False, lambda: belts(base, "woman", "tunic.w")),
        "robebelt.m": ("man", False, lambda: belts(base, "man", "robe.m")), "robebelt.w": ("woman", False, lambda: belts(base, "woman", "robe.w")),
        "swordbelt": ("man", False, lambda: belts(base, "man", "surcoat")), "jackbelt": ("man", False, lambda: belts(base, "man", "jack")),
        "cord.m": ("man", False, lambda: belts(base, "man", "robe.m", round_=True)), "cord.w": ("woman", False, lambda: belts(base, "woman", "robe.w", round_=True)),
        "purse.m": ("man", False, lambda: purse(base, "man", "robe.m")), "purse.w": ("woman", False, lambda: purse(base, "woman", "robe.w")),
        # Without sleeves, for whoever shows the shirt under it.
        "kirtle.m": ("man", False, lambda: wear.coat(M("man"), sleeve=0, ease=.026, flare=.10, hips=.05, neck=1.45, collar=.012, seed=11)),
        "kirtle.w": ("woman", False, lambda: wear.coat(M("woman"), sleeve=0, waist=1.055, hem=.04, neck=1.40, tilt=.85, bow=3, collar=.013, ease=.017, flare=.18, spare=.02, seed=12, hips=.036)),
        # Worn on the head.
        "coif": ("man", True, lambda: coif(base)),
        "kerchief": ("woman", True, lambda: kerchief(base)),
        "veil": ("woman", True, lambda: wear.over_head(M("woman"), ease=.013, window=1.25, low=lambda a: 1.36 - .10 * (1 - np.cos(a)) / 2, rows=9, slope=.12, spare=1.05, wave=.012, seed=3)),
        "wimple": ("woman", True, lambda: wear.over_head(M("woman"), chin=.004, ease=.007, window=1.0, shut=5, rows=9, low=1.33, slope=1.3, spare=1.03, seed=4)),
        "hood": ("man", True, lambda: wear.over_head(M("man"), ease=.022, window=.98, shut=5, rows=13, low=1.20, slope=.9, spare=1.05, seed=5, clear=.008, wave=.004)),
        "mailhood": ("man", True, lambda: wear.over_head(M("man"), chin=.004, ease=.009, window=.95, shut=5, rows=9, low=1.30, slope=1.3, spare=1.02, seed=6, stiff=.4)),
        "bascinet": ("man", True, lambda: bascinet(base)),
        "slit": ("man", True, lambda: (*joined(plate(base, -1.0, -.12, -.062, -.050, .002), plate(base, .12, 1.0, -.062, -.050, .002)), None)),
        "cross": ("man", True, lambda: (*joined(plate(base, -.09, .09, -.180, .060, .003), plate(base, -1.15, 1.15, -.046, -.026, .003), plate(base, -1.15, 1.15, -.084, -.066, .003)), None)),
        "nose": ("man", True, lambda: (*joined(lump(np.array([0, 1.585 * M("man").k, M("man").v[:M("man").base.skin][np.abs(M("man").v[:M("man").base.skin, 1] - 1.57 * M("man").k) < .02, 2].max() + .006]),
                                                     np.array([.013, .062, .0025]), 5, 10, 6, "head")), None)),
        "feather": ("man", True, lambda: feather(base)),
    }
    for name, k in HATS.items(): made[name] = ("man", True, lambda k=k: (*wear.lathe(M("man"), **k), None))
    return made


def step_wear(base, names):
    import time
    MADE.mkdir(parents=True, exist_ok=True)
    all_ = wardrobe(base)
    for name in names or all_:
        body, on_head, make = all_[name]
        t = time.time()
        c, x, picture = make()
        if not np.isfinite(x).all(): raise SystemExit(name + " has torn")
        np.savez_compressed(MADE / (name + ".npz"), x=x, quads=c.quads, uv=c.uv, metres=c.metres, uvq=c.uvq, w=c.w.astype(np.float32), hang=c.hang, open=c.open,
                            piece=np.broadcast_to(c.piece, len(c.quads)), waist=getattr(c, "waist", 0), body=body, on_head=on_head, **({} if picture is None else {"picture": (np.clip(picture, 0, 1) * 255 + .5).astype(np.uint8)}))
        print(f"  {name}: {len(x)} places, {time.time() - t:.0f} s", flush=True)


# ---------------------------------------------------------------- hair that no pack has: beards, a tonsure, a bald man's rest

def face_map(m):
    """For the skin of a head: how much beard grows there, and how much hair, from where things are on a face."""
    k, v = m.k, m.v[: m.base.skin]
    n = m.n[: m.base.skin]
    x, y, z = np.abs(v[:, 0]) / k, v[:, 1] / k, v[:, 2] / k
    ramp = lambda a, b, t: np.clip((t - a) / (b - a), 0, 1)
    eye = m.base.joint(m.v, "eye.L____head") / k
    up = eye[1]                                                                    # everything is measured from the eyes
    ear = eye[2] - 0.075                                                           # just before the ears
    line = np.interp(x, [0, .024, .034, .05, .066, .08], [-.052, -.056, -.066, -.052, -.020, .010])        # the upper edge of a beard, from the lip out to the ear
    beard = ramp(0, -.010, y - up - line) * ramp(ear - .008, ear + .006, z) * ramp(-.165, -.140, y - up)
    beard *= 1 - ramp(.031, .025, x) * ramp(-.083, -.078, y - up) * ramp(-.060, -.064, y - up) * ramp(.09, .10, z)      # not on the lips
    moustache = ramp(.036, .030, x) * ramp(-.066, -.061, y - up) * ramp(-.046, -.051, y - up) * ramp(.10, .11, z)
    on_ear = ramp(.068, .073, x) * ramp(-.040, -.030, y - up)
    beard = np.maximum(beard, moustache) * (1 - on_ear)
    # From the forehead down the temples to just before the ears, and behind them to the nape.
    temple = np.interp(y - up, [.000, .030, .066], [eye[2] - .066, eye[2] - .052, eye[2] - .030])
    scalp = np.maximum(ramp(.052, .066, y - up - .10 * x), np.maximum(ramp(temple + .006, temple - .006, z) * ramp(-.004, .010, y - up), ramp(eye[2] - .085, eye[2] - .100, z) * ramp(-.075, -.055, y - up)))
    scalp *= 1 - on_ear * ramp(.040, .025, y - up) * ramp(eye[2] - .115, eye[2] - .100, z)
    scalp *= m.w[: m.base.skin, [BONE["head"], BONE["neck"], BONE["lids"]]].sum(1) > 0.5
    return beard, moustache, scalp


def strands(base, name, seed=1):
    """
    Hair as strips lying over the skin, each from one place on it: (places, quads, uv, the three corners it hangs on, their
    shares, how far off).
    """
    m = Model.of(base, "man")
    k = m.k
    rng = np.random.default_rng(seed)
    beard, moustache, scalp = face_map(m)
    v, tri = m.v, m.tri
    eye = m.base.joint(m.v, "eye.L____head")
    mid = v[tri].mean(1)
    how = {"beard.short": (beard, 700, .018, .0125), "beard.full": (beard, 640, .044, .014), "beard.long": (beard, 620, .110, .016), "moustache": (moustache, 110, .028, .010),
           "ring": (scalp, 520, .038, .024)}[name]
    grow = how[0][tri].mean(1)
    if name == "ring": grow = grow * (mid[:, 1] < eye[1] + .058 * k) * (mid[:, 1] > eye[1] - .055 * k) * (mid[:, 2] < eye[2] - .050 * k)
    a = np.linalg.norm(np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]]), axis=1) * (grow > .25)
    picks = rng.choice(len(tri), how[1] * 6, p=a / a.sum())
    b = rng.random((len(picks), 2)); b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    share = np.stack([1 - b.sum(1), b[:, 0], b[:, 1]], 1)
    p = (v[tri[picks]] * share[..., None]).sum(1)
    # Evenly spread: of too many, those are dropped that stand next to one already kept.
    from scipy.spatial import cKDTree
    gap = np.sqrt(a.sum() / 2 / how[1]) * 0.80
    near = cKDTree(p).query_ball_point(p, gap)
    keep, gone = [], np.zeros(len(p), bool)
    for i in range(len(p)):
        if gone[i]: continue
        keep.append(i); gone[near[i]] = True
    picks, share, p = picks[keep], share[keep], p[keep]
    n = (m.n[tri[picks]] * share[..., None]).sum(1); n /= np.linalg.norm(n, axis=1, keepdims=True)
    g = grow[picks]
    rows = 4 if name != "beard.short" else 3
    out, quads, uv, ids, shares, off = [], [], [], [], [], []
    down = np.array([0, -1.0, 0])
    for i in range(len(p)):
        long = how[2] * k * rng.uniform(.7, 1.15) * (0.55 + 0.45 * g[i])
        x, y = p[i, 0] / k, (p[i, 1] - eye[1]) / k
        if name == "beard.long": long *= np.interp(abs(x), [0, .03, .07], [1.25, .9, .30])
        if name == "beard.full": long *= np.interp(abs(x), [0, .03, .07], [1.15, 1.0, .45])
        on_lip = name != "ring" and y > -.066 and abs(x) < .034
        if on_lip: long = min(long, .026 * k)
        # Down, and away from the middle; over the lip mostly to the sides.
        way = down + np.array([np.sign(x) * (1.1 if on_lip else .10), 0, .10]) + rng.normal(0, .16, 3)
        if name == "ring": way = down + np.array([0, 0, -.55]) + rng.normal(0, .16, 3)
        lift = (.0012, .0045, .0075, .0095) if name in ("ring", "beard.short") else (.001, .006, .010, .012)
        lay = way - n[i] * (way @ n[i]); lay /= np.linalg.norm(lay)
        wide = how[3] * k * rng.uniform(.75, 1.2)
        side = np.cross(n[i], lay)
        column = rng.integers(0, 8)
        first = len(out)
        q, at = p[i].copy(), lay.copy()
        for r in range(rows):
            t = r / (rows - 1)
            o = q + n[i] * lift[min(3, int(t * 3 + .5))] * (1 + (long / .05) * t * (0.5 if name != "ring" else 0.05))
            w = wide * (1 - .35 * t)
            for s in (-.5, 0, .5):
                e = o + side * s * w - n[i] * abs(s) * w * .35
                out.append(e); uv.append([(column + .5 + s * .94) / 8, 1 - t]); ids.append(tri[picks[i]]); shares.append(share[i]); off.append(e - p[i])
            # Gravity takes over from the way it grew.
            at = at * (1 - .75 * t) + down * .75 * t; at /= np.linalg.norm(at)
            q = q + at * long / (rows - 1)
        for r in range(rows - 1):
            for s in range(2):
                c = first + r * 3 + s
                quads.append([c, c + 3, c + 4, c + 1])
    return np.array(out), np.array(quads), np.array(uv), np.array(ids), np.array(shares), np.array(off)


def combed(base, name, seed=2):
    """
    Whole heads of hair, in the cuts one sees in the margins of old books: strands that leave the crown, or a parting, lie on
    the skull as long as there is any under them, and then hang. Each ends where the scissors went, which differs from cut to cut.
    """
    from scipy.spatial import cKDTree
    m = Model.of(base, "man")
    k = m.k
    rng = np.random.default_rng(seed)
    scalp = face_map(m)[2]
    skin = m.v[: base.skin] + m.pressed()[: base.skin] * 0.5
    n = normals(skin, m.tri)
    tri = m.tri
    head = (skin[:, 1] > 1.12 * k) & (m.w[: base.skin][:, wear.ARMS].sum(1) < .4)
    near = cKDTree(skin[head])
    at_head, n_head = skin[head], n[head]
    eye = base.joint(m.v, "eye.L____head")
    crown = np.array([0, skin[:, 1].max(), eye[2] - .100 * k])
    # Height of the ends over the eyes: in front, at the sides, behind; whether it is parted; how thick it lies; how wide a strand.
    fringe, side, nape, parted, thick, wide, count = {
        "crop": (.050, .012, -.050, 0, .010, .021, 300), "page": (.026, -.072, -.098, 0, .015, .025, 330), "loose": (-.17, -.21, -.24, 1, .013, .026, 330),
        "maid": (-.30, -.36, -.40, 1, .013, .027, 360)}[name]
    grow = scalp[tri].mean(1) * (skin[tri].mean(1)[:, 1] > eye[1] - .045 * k)
    area = np.linalg.norm(np.cross(skin[tri[:, 1]] - skin[tri[:, 0]], skin[tri[:, 2]] - skin[tri[:, 0]]), axis=1) * (grow > .5)
    # Those at the top cover all the others and are what one sees.
    area *= 1 + 1.5 * np.clip((skin[tri].mean(1)[:, 1] - eye[1]) / (.11 * k), 0, 1)
    picks = rng.choice(len(tri), count * 5, p=area / area.sum())
    b = rng.random((len(picks), 2)); b = np.where(b.sum(1, keepdims=True) > 1, 1 - b, b)
    p = (skin[tri[picks]] * np.stack([1 - b.sum(1), b[:, 0], b[:, 1]], 1)[..., None]).sum(1)
    gap = np.sqrt((np.linalg.norm(np.cross(skin[tri[:, 1]] - skin[tri[:, 0]], skin[tri[:, 2]] - skin[tri[:, 0]]), axis=1) * (grow > .5)).sum() / 2 / count) * .78
    keep, gone, close = [], np.zeros(len(p), bool), cKDTree(p).query_ball_point(p, gap)
    for i in range(len(p)):
        if not gone[i]: keep.append(i); gone[close[i]] = True
    p = p[keep]
    step, rows = .009 * k, 8 if nape > -.2 else 11
    out, quads, uv = [], [], []
    for root in p:
        high = np.clip((root[1] - eye[1]) / (.115 * k), 0, 1)
        lift = (.002 + thick * (.25 + .75 * high) * rng.uniform(.55, 1.05)) * k
        s = np.sign(root[0]) if abs(root[0]) > 1e-4 else 1
        away = root - crown
        if parted: away = np.array([s * (1.0 + 2 * high), -.2, (-.5 if root[2] > crown[2] + .05 * k else -.2)])
        away = away / max(np.linalg.norm(away), 1e-6) + rng.normal(0, .13, 3)
        q, line, outs, way = root.copy(), [root + 0], [], None
        for turn in range(90):
            _, i = near.query(q, 4)
            o = n_head[i].mean(0); o /= np.linalg.norm(o)
            over = ((q - at_head[i]) * o).sum(1).mean()
            free = o[1] < -.12 or over > lift * 1.8
            want = away * high * max(0, 1 - turn / 9) + np.array([0, -1.0, 0]) * (.25 + min(turn / 6, 1.2))
            if parted and q[2] > eye[2] - .035 * k and q[1] < eye[1] + .070 * k: want += [s * .35, 0, -.9]
            if not free: want = want - o * (want @ o)
            want /= max(np.linalg.norm(want), 1e-6)
            way = want if way is None else way * .55 + want * .45
            way /= np.linalg.norm(way)
            q = q + way * step
            _, i = near.query(q, 4)
            o = n_head[i].mean(0); o /= np.linalg.norm(o)
            over = ((q - at_head[i]) * o).sum(1).mean()
            aim = lift * min(1, (turn + 1) / 4)
            q = q + o * (aim - over) * (1.0 if over < aim else (0 if free else .5))
            line.append(q.copy()); outs.append(o)
            front = np.clip((q[2] - (eye[2] - .045 * k)) / (.030 * k), 0, 1)
            behind = np.clip((eye[2] - .10 * k - q[2]) / (.05 * k), 0, 1)
            ends = side + (fringe - side) * front + (nape - side) * behind
            if q[1] < eye[1] + (ends + rng.normal(0, .006)) * k: break
        line, outs = np.array(line), np.array([outs[0]] + outs)
        # What would lie across the top of a shoulder ends there.
        wide_ = np.abs(line[:, 0]) > .128 * k
        if wide_.any(): line, outs = line[: wide_.argmax()], outs[: wide_.argmax()]
        if len(line) < 3: continue
        t = np.linspace(0, 1, rows) ** 1.35 * (len(line) - 1)
        line = np.stack([np.interp(t, np.arange(len(line)), line[:, c]) for c in range(3)], 1)
        outs = np.stack([np.interp(t, np.arange(len(outs)), outs[:, c]) for c in range(3)], 1)
        ahead = np.gradient(line, axis=0)
        across_ = np.cross(outs, ahead); across_ /= np.maximum(np.linalg.norm(across_, axis=1, keepdims=True), 1e-9)
        w = wide * k * rng.uniform(.75, 1.25) * np.interp(np.arange(rows), [0, 1, rows - 2, rows - 1], [.75, 1, 1, .75])
        column, first = rng.integers(0, 8), len(out)
        for r in range(rows):
            for c in (-.5, 0, .5):
                e = line[r] + across_[r] * c * w[r] - outs[r] * abs(c) * w[r] * .30
                out.append(e); uv.append([(column + .5 + c * .94) / 8, 1 - r / (rows - 1) * .97])
        for r in range(rows - 1):
            for c in range(2):
                f = first + r * 3 + c
                quads.append([f, f + 3, f + 4, f + 1])
    x = np.array(out)
    # Nothing of it is under the skin.
    d, i = near.query(x)
    deep = ((x - at_head[i]) * n_head[i]).sum(1)
    x = x + n_head[i] * np.clip(.0015 * k - deep, 0, .02)[:, None]
    return x, np.array(quads), np.array(uv), *wear.fitted_to(m, x)


# ---------------------------------------------------------------- how faces differ

def morphs(base):
    """Everything a face can be given more or less of. A name ending in - is the other way along the same line."""
    lr = lambda t: [f"{t[0]}/{s}-{t[1]}" for s in "lr"]
    lines = {
        "round": (["head/head-round"], ["head/head-rectangular"]), "square": (["head/head-square"], ["head/head-oval"]),
        "tapered": (["head/head-invertedtriangular"], ["head/head-triangular"]), "diamond": (["head/head-diamond"], None),
        "fat": (["head/head-fat-incr"], ["head/head-fat-decr"]), "age": (["head/head-age-incr"], ["head/head-age-decr"]),
        "wide": (["head/head-scale-horiz-incr"], ["head/head-scale-horiz-decr"]), "long": (["head/head-scale-vert-incr"], ["head/head-scale-vert-decr"]),
        "cheekbones": (lr(("cheek", "cheek-bones-incr")), lr(("cheek", "cheek-bones-decr"))), "cheeks": (lr(("cheek", "cheek-volume-incr")), lr(("cheek", "cheek-volume-decr"))),
        "hollow": (lr(("cheek", "cheek-inner-decr")), lr(("cheek", "cheek-inner-incr"))),
        "chinwide": (["chin/chin-width-incr"], ["chin/chin-width-decr"]), "chinhigh": (["chin/chin-height-incr"], ["chin/chin-height-decr"]),
        "chinout": (["chin/chin-prominent-incr"], ["chin/chin-prominent-decr"]), "underbite": (["chin/chin-prognathism-incr"], ["chin/chin-prognathism-decr"]),
        "cleft": (["chin/chin-cleft-incr"], None), "jaw": (["chin/chin-bones-incr"], ["chin/chin-bones-decr"]), "jowls": (["chin/chin-jaw-drop-incr"], ["chin/chin-jaw-drop-decr"]),
        "double": (["neck/neck-double-incr"], None),
        "ears": (lr(("ears", "ear-scale-incr")), lr(("ears", "ear-scale-decr"))), "earsout": (lr(("ears", "ear-wing-incr")), lr(("ears", "ear-wing-decr"))),
        "lobes": (lr(("ears", "ear-lobe-incr")), lr(("ears", "ear-lobe-decr"))),
        "browsup": (["eyebrows/eyebrows-trans-up"], ["eyebrows/eyebrows-trans-down"]), "browsslant": (["eyebrows/eyebrows-angle-up"], ["eyebrows/eyebrows-angle-down"]),
        "browsout": (["eyebrows/eyebrows-trans-forward"], ["eyebrows/eyebrows-trans-backward"]),
        "eyes": (lr(("eyes", "eye-scale-incr")), lr(("eyes", "eye-scale-decr"))), "eyesapart": (lr(("eyes", "eye-trans-out")), lr(("eyes", "eye-trans-in"))),
        "eyesinner": (lr(("eyes", "eye-corner1-up")), lr(("eyes", "eye-corner1-down"))), "eyesouter": (lr(("eyes", "eye-corner2-up")), lr(("eyes", "eye-corner2-down"))),
        "eyesopen": (lr(("eyes", "eye-height2-incr")), lr(("eyes", "eye-height2-decr"))), "bags": (lr(("eyes", "eye-bag-incr")), lr(("eyes", "eye-bag-decr"))),
        "eyefold": (lr(("eyes", "eye-eyefold-down")), lr(("eyes", "eye-eyefold-up"))), "deepset": (lr(("eyes", "eye-push1-in")), lr(("eyes", "eye-push1-out"))),
        "forehead": (["forehead/forehead-scale-vert-incr"], ["forehead/forehead-scale-vert-decr"]), "bulging": (["forehead/forehead-nubian-incr"], ["forehead/forehead-nubian-decr"]),
        "temples": (["forehead/forehead-temple-incr"], ["forehead/forehead-temple-decr"]),
        "mouthwide": (["mouth/mouth-scale-horiz-incr"], ["mouth/mouth-scale-horiz-decr"]), "upperlip": (["mouth/mouth-upperlip-volume-incr"], ["mouth/mouth-upperlip-volume-decr"]),
        "lowerlip": (["mouth/mouth-lowerlip-volume-incr"], ["mouth/mouth-lowerlip-volume-decr"]), "mouthup": (["mouth/mouth-trans-up"], ["mouth/mouth-trans-down"]),
        "smile": (["mouth/mouth-angles-up"], ["mouth/mouth-angles-down"]), "laughlines": (["mouth/mouth-laugh-lines-in"], ["mouth/mouth-laugh-lines-out"]),
        "dimples": (["mouth/mouth-dimples-in"], None), "cupid": (["mouth/mouth-cupidsbow-incr"], ["mouth/mouth-cupidsbow-decr"]),
        "noselong": (["nose/nose-scale-vert-incr"], ["nose/nose-scale-vert-decr"]), "nosewide": (["nose/nose-scale-horiz-incr"], ["nose/nose-scale-horiz-decr"]),
        "noseout": (["nose/nose-scale-depth-incr"], ["nose/nose-scale-depth-decr"]), "nosehump": (["nose/nose-hump-incr"], ["nose/nose-hump-decr"]),
        "nosecurve": (["nose/nose-curve-convex"], ["nose/nose-curve-concave"]), "nosetip": (["nose/nose-point-up"], ["nose/nose-point-down"]),
        "nosetipwide": (["nose/nose-point-width-incr"], ["nose/nose-point-width-decr"]), "nosebridge": (["nose/nose-width1-incr"], ["nose/nose-width1-decr"]),
        "nostrils": (["nose/nose-nostrils-width-incr"], ["nose/nose-nostrils-width-decr"]), "noseflare": (["nose/nose-flaring-incr"], ["nose/nose-flaring-decr"]),
        "greek": (["nose/nose-greek-incr"], ["nose/nose-greek-decr"]), "nosebase": (["nose/nose-base-up"], ["nose/nose-base-down"]), "nosevolume": (["nose/nose-volume-incr"], ["nose/nose-volume-decr"]),
    }
    m = Model.of(base, "man")
    out = {}
    # Nothing moves where the neck goes into the clothes.
    ease = np.clip((m.v[:, 1] / m.k - 1.43) / 0.035, 0, 1)
    ease = ease * ease * (3 - 2 * ease)
    for name, sides in lines.items():
        for sign, targets in zip(("", "-"), sides):
            if targets is None: continue
            d = np.zeros_like(base.v)
            for t in targets:
                i, by = mh.target(t)
                d[i] += by * 0.1
            d *= ease[:, None]
            i = np.nonzero(np.abs(d).max(1) > 2e-5)[0]
            out[name + sign] = (i, d[i])
    d = m.pressed()
    i = np.nonzero(np.abs(d).max(1) > 2e-5)[0]
    out["pressed"] = (i, d[i])
    return out


# ---------------------------------------------------------------- pictures

SKIN_PICTURE = (1616, 1376)
# Where the islands of MakeHuman's layout go in ours. Box in its uv (0 at the bottom), size and corner in pixels of ours, 0 at the top.
# The face and the hands keep all the detail there is; what is nearly always covered does not.
ISLANDS = [((0.640, 0.1485, 1.000, 0.820), (737, 1372), (2, 2)),
           ((0.355, 0.000, 0.775, 0.200), (860, 410), (752, 2)),
           ((0.000, 0.700, 0.760, 0.985), (778, 290), (752, 420)),
           ((0.100, 0.120, 0.660, 0.750), (400, 450), (752, 720)),
           ((0.010, 0.000, 0.370, 0.176), (440, 215), (1164, 720)),
           ((0.750, 0.000, 0.935, 0.150), (150, 121), (1164, 945)),
           ((0.005, 0.540, 0.155, 0.640), (92, 61), (1330, 945))]
SKINS = {"man.young": "young_caucasian_male", "man.young2": "young_caucasian_male2", "man.middle": "middleage_caucasian_male", "man.old": "old_caucasian_male",
         "woman.young": "young_caucasian_female", "woman.young2": "young_caucasian_female2", "woman.middle": "middleage_caucasian_female", "woman.old": "old_caucasian_female"}
# (folder of MakeHuman's pack, picture, how much of it is kept when far, whether men, women or both can have it)
HAIR = {"short01": ("short01_diffuse.png", .35), "short02": ("short02_diffuse.png", .4), "short04": ("short04_diffuse.png", .7), "long01": ("long01_diffuse.png", .4),
        "braid01": ("braid01_diffuse.png", .35), "ponytail01": ("ponytail01_diffuse.png", .35)}
BROWS = ["eyebrow001", "eyebrow004", "eyebrow007"]
POLY_HAVEN = "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/"
# In the order of PersonStuff from Wool on: the photograph, metres to a tile, how much of its relief and of its light and dark.
FABRICS = [("wool", "poly_wool_herringbone", .27, 1.5, 1.0), ("linen", "rough_linen", .27, 1.3, .9), ("leather", "brown_leather", .40, 1.0, .8), ("fur", "curly_teddy_natural", .22, 1.8, 2.0),
           ("mail", None, .064, 1, 1), ("steel", None, .30, 1, 1), ("quilt", "rough_linen", .24, 1, 1), ("silk", "floral_jacquard", .38, .8, 1.6), ("brass", None, .15, 1, 1), ("straw", None, .10, 1, 1)]


def skin_uv(uv, faces):
    """Our uv for every corner of every face (0 at the top): each face is on one island."""
    out = np.zeros(faces.shape + (2,))
    done = np.zeros(len(faces), bool)
    at = uv[faces]
    for (a, b, c, d), (w, h), (x, y) in ISLANDS:
        inside = ~done & (at.min((1, 2)) > -1) & ((at >= (a - 1e-6, b - 1e-6)) & (at <= (c + 1e-6, d + 1e-6))).all((1, 2))
        q = (at[inside] - (a, b)) / (c - a, d - b)
        out[inside] = np.stack([(x + q[..., 0] * w) / SKIN_PICTURE[0], (y + (1 - q[..., 1]) * h) / SKIN_PICTURE[1]], -1)
        done |= inside
    return out, done


def skin_picture(name):
    """A skin with its islands moved."""
    from PIL import Image
    src = Image.open(next((mh.system_pack() / "skins" / name).glob("*.png"))).convert("RGB")
    out = np.zeros((SKIN_PICTURE[1], SKIN_PICTURE[0], 3), np.float32)
    W, H = src.size
    out[:] = np.asarray(src.crop((int(.70 * W), int(.35 * H), int(.95 * W), int(.45 * H))).resize((8, 8)), np.float32).mean((0, 1)) / 255
    for (a, b, c, d), (w, h), (x, y) in ISLANDS:
        piece = src.crop((round(a * W), round((1 - d) * H), round(c * W), round((1 - b) * H))).resize((w, h), Image.LANCZOS)
        out[y:y + h, x:x + w] = np.asarray(piece, np.float32) / 255
    return out


def drawn_hair():
    """Eight strips of hair side by side, root at the top: each a few dozen strands that part and thin out towards the end."""
    from scipy.ndimage import gaussian_filter1d
    rng = np.random.default_rng(4)
    s = 2048
    light, solid = np.zeros((s, s), np.float32), np.zeros((s, s), np.float32)
    y = np.arange(s)
    t = y / s
    for column in range(8):
        x0, w = column * s / 8, s / 8
        for k in range(125):
            a = np.clip(rng.normal(.5, .19), .06, .94)
            curl = gaussian_filter1d(rng.normal(0, 1, s), 160) * 160 ** .5 * w * rng.uniform(.03, .10)
            x = x0 + w * (.5 + (a - .5) * (1 - .15 * t)) + (curl - curl[0]) * t
            end = (rng.uniform(.62, 1.0) if k % 3 else rng.uniform(.3, .7)) * (1 - .35 * abs(a - .5))
            r = rng.uniform(1.4, 2.7) * np.clip((end - t) / .35, 0, 1) ** .7
            shade = rng.uniform(.25, .85)
            lo = np.clip((x - 4).astype(int), int(x0) + 2, int(x0 + w) - 11)
            for d in range(9):
                xx = lo + d
                cover = np.clip(r - np.abs(xx + .5 - x) + .5, 0, 1) * (t < end)
                light[y, xx] = light[y, xx] * (1 - cover) + shade * cover * (1.05 - .35 * np.abs(xx + .5 - x) / np.maximum(r, .5))
                solid[y, xx] = np.maximum(solid[y, xx], cover)
    return light, solid


def drawn_feather(size=512):
    y, x = np.mgrid[0:size, 0:size] / size
    u = np.abs(x - .5) * 2
    wide = np.sin(np.pi * np.clip(y * .92 + .05, 0, 1)) ** .5 * .95
    barbs = .5 + .5 * np.sin((y * 90 - u * 14) * 2 * np.pi)
    ragged = .10 * np.sin(y * 71) * np.sin(y * 37 + x * 5)
    solid = np.clip((wide + ragged - u) * 12, 0, 1)
    light = .45 + .25 * barbs * (u > .05) + .3 * (u < .035) + .25 * np.sin(y * 34 * np.pi / 2) * (u > .05) * .4
    return np.clip(light, 0, 1), solid


def drawn_weave(kind, size=512):
    """Brightness, height and openness of what has no photograph."""
    y, x = np.mgrid[0:size, 0:size] / size
    rng = np.random.default_rng(3)
    from scipy.ndimage import gaussian_filter
    wrap = lambda s: gaussian_filter(rng.normal(0, 1, (size, size)), s, mode="wrap") * s * 3.5
    if kind == "mail":
        # Every ring goes through four others: rows that lean one way and the next the other.
        n, height = 8, np.full((size, size), -1.0)
        for row in range(-1, 2 * n + 2):
            for col in range(-1, n + 2):
                cx, cy = (col + .5 * (row % 2)) / n, row / (2 * n)
                dx, dy = (x - cx) * n, (y - cy) * n
                r = np.hypot(dx, dy * 1.05)
                lean = dy * (.9 if row % 2 else -.9)
                tube = np.sqrt(np.maximum(0, 1 - ((r - .47) / .115) ** 2)) * .35
                height = np.where((np.abs(r - .47) < .115) & (tube + lean > height), tube + lean, height)
        inside = height > -.99
        h = np.where(inside, height, -.8)
        return np.where(inside, .62 + .2 * h, .10), gaussian_filter(h, .8, mode="wrap") * .010, np.where(inside, np.clip(.75 + .5 * h, 0, 1), 0.05)
    if kind in ("steel", "brass"):
        dents = wrap(18) * (1.0 if kind == "steel" else .5)
        scratch = np.zeros((size, size))
        for _ in range(260):
            a, l = rng.uniform(0, 7), rng.uniform(20, 160)
            t = np.arange(int(l))
            px, py = (rng.uniform(0, size) + np.cos(a) * t).astype(int) % size, (rng.uniform(0, size) + np.sin(a) * t).astype(int) % size
            scratch[py, px] = rng.uniform(.3, 1)
        scratch = gaussian_filter(scratch, .6, mode="wrap")
        stain = np.clip(.5 + .5 * wrap(30), 0, 1)
        return np.clip(.54 - .10 * stain + .10 * scratch, 0, 1), dents * .0009 - scratch * .0002, np.clip(.25 + .5 * stain + scratch * .3, 0, 1)
    if kind == "quilt":
        u = (x * 6) % 1
        roll = np.sqrt(np.maximum(0, 1 - (2 * u - 1) ** 2))
        stitch = (np.abs(u - .5) > .47) * (np.sin(y * 2 * np.pi * 40) > 0)
        pucker = np.sin(y * 2 * np.pi * 20 + np.sin(x * 2 * np.pi * 6) * 2) * (1 - roll) * .15
        return .46 + .10 * roll - .15 * stitch, (roll + pucker) * .008 + wrap(6) * .0004, np.clip(.25 + .85 * roll, 0, 1)
    if kind == "straw":
        # A plait a finger wide sewn round and round.
        row = y * 8
        v = row % 1
        lean = np.where(v < .5, x * 24 + v * 3, x * 24 - v * 3 + 1.5)
        stalk = np.abs(np.sin(np.pi * lean)) ** .6
        edge = np.minimum(v, 1 - v) * 2
        tone = np.clip(.5 + .22 * wrap(3), .25, .8)
        return tone * (.55 + .45 * stalk) * (.6 + .4 * np.clip(edge * 5, 0, 1)), (stalk * .7 + np.clip(edge * 3, 0, 1)) * .0016, np.clip(edge * 4, .2, 1) * (.5 + .5 * stalk)


def fabric(name, photograph, metres, relief, contrast, size=512):
    """One fabric: brightness about a half, the slope across and along, and how open or how shiny; four grey pictures in one."""
    from PIL import Image
    from scipy.ndimage import gaussian_filter
    slope = lambda h: (-(np.roll(h, -1, 1) - np.roll(h, 1, 1)) * size / metres / 2, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * size / metres / 2)
    if photograph:
        def read(kind, other=None):
            for k in (kind, other):
                if k is None: continue
                try: p = mh.got(f"ph/{photograph}_{kind}_1k.jpg", f"{POLY_HAVEN}{photograph}/{photograph}_{k}_1k.jpg")
                except OSError: continue
                return np.asarray(Image.open(p).convert("RGB").resize((size, size), Image.LANCZOS), np.float32) / 255
            raise SystemExit(f"no {kind} of {photograph}")
        l = read("diff", "albedo") @ np.array([.3, .59, .11])
        l = l / gaussian_filter(l, 60, mode="wrap")
        n = read("nor_gl") * 2 - 1
        nx, ny = n[..., 0] * relief, n[..., 1] * relief
        light = np.clip(.5 * (1 + (l - 1) * contrast), 0, 1)
        open_ = 1 - read("rough")[..., 0]
        open_ = np.clip(.5 + (open_ - open_.mean()) * 2.5, 0, 1)
        if name == "quilt":
            tone, h, open_ = drawn_weave("quilt", size)
            sx, sy = slope(h)
            nx, ny = nx * .8 + sx, ny * .8 + sy
            light = light * tone * 2
    else:
        light, h, open_ = drawn_weave(name, size)
        nx, ny = slope(h)
        k = 1 / np.sqrt(1 + nx ** 2 + ny ** 2)
        nx, ny = nx * k, ny * k
    return four_in_one(light, np.clip(nx * .5 + .5, 0, 1), np.clip(ny * .5 + .5, 0, 1), open_)


def four_in_one(a, b, c, d):
    """Four pictures that must not run into each other, as colours do in a compressed picture: side by side, in grey."""
    return np.concatenate([np.concatenate([a, b], 1), np.concatenate([c, d], 1)], 0)


def folds(p):
    """
    What a picture of folds becomes. Where the cloth was made far finer than the mesh turns away from it altogether, at the
    end of a sleeve or under a belt, the relief lies flat and no light gets in: there it is held to what a fold can be, or
    the rim of every cuff is a black ring.
    """
    way = p[..., :2] * 2 - 1
    steep = np.linalg.norm(way, axis=2, keepdims=True)
    way = way * np.minimum(1, .72 / np.maximum(steep, 1e-3)) * .5 + .5
    return four_in_one(way[..., 0], way[..., 1], np.maximum(p[..., 2], .30), np.ones(p.shape[:2]))


def step_pictures(base):
    from PIL import Image
    OUT.mkdir(parents=True, exist_ok=True)
    note = {"skinSize": list(SKIN_PICTURE), "skins": [], "hair": [], "small": [], "weave": []}
    pack = mh.system_pack()

    def save(name, a, q):
        Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / name, quality=q, method=6)
        return name

    def shrunk(path, size):
        im = np.asarray(Image.open(path).convert("RGBA"), np.float32) / 255
        # What is see-through takes the colour of what is not, or the edges go dark.
        rgb = im[..., :3] * im[..., 3:]
        small = np.asarray(Image.fromarray((np.concatenate([rgb, im[..., 3:]], 2) * 255).astype(np.uint8), "RGBa").convert("RGBA").resize((size, size), Image.LANCZOS), np.float32) / 255
        good = small[..., 3] > .05
        rgb = wear.bleed(small[..., :3], good, (.3, .3, .3)) if not good.all() else small[..., :3]
        return np.concatenate([rgb, small[..., 3:]], 2)

    for name, of in SKINS.items():
        a = skin_picture(of)
        face = a[300:1000, 150:600].reshape(-1, 3)
        note["skins"].append({"file": save(f"skin_{name.replace('.', '_')}.webp", a, 84), "name": name, "mean": [round(float(x), 3) for x in np.median(face, 0)]})
    for name, (file, _) in HAIR.items():
        a = shrunk(pack / "hair" / name / file, 1024)
        l = a[..., :3] @ np.array([.3, .59, .11])
        mean = l[a[..., 3] > .5].mean()
        l = np.clip(.45 + (l - mean) * .32 / max(l[a[..., 3] > .5].std(), .02) * .5, 0, 1)
        note["hair"].append({"file": save(f"hair_{name}.webp", np.dstack([l, l, l, a[..., 3]]), 80), "name": name})
    l, a = drawn_hair()
    a = np.dstack([l, l, l, a])
    a = np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS), np.float32) / 255
    note["hair"].append({"file": save("hair_drawn.webp", a, 80), "name": "drawn"})
    for name in BROWS: note["small"].append({"file": save(f"{name}.webp", shrunk(pack / "eyebrows" / name / f"{name}.png", 512), 80), "name": name})
    note["small"].append({"file": save("lashes.webp", shrunk(pack / "eyelashes" / "eyelashes01" / "eyelashes01.png", 512), 80), "name": "lashes"})
    note["small"].append({"file": save("eye.webp", shrunk(pack / "eyes" / "materials" / "grey_eye.png", 512), 88), "name": "eye"})
    l, a = drawn_feather()
    note["small"].append({"file": save("feather.webp", np.dstack([l, l, l, a]), 80), "name": "feather"})
    for f in sorted(MADE.glob("*.npz")):
        with np.load(f) as z:
            if "picture" not in z: continue
            p = z["picture"].astype(np.float32) / 255
        note["small"].append({"file": save(f"folds_{f.stem}.webp", folds(p), 80), "name": f.stem, "four": True})
    for name, photograph, metres, relief, contrast in FABRICS:
        note["weave"].append({"file": save(f"weave_{name}.webp", fabric(name, photograph, metres, relief, contrast), 82), "name": name, "metres": metres, "four": True})
    (OUT / "manifest.json").write_text(json.dumps(note, indent=1))
    print(f"  {len(list(OUT.glob('*.webp')))} pictures, {sum(f.stat().st_size for f in OUT.glob('*.webp')) / 1e6:.1f} MB")


# ---------------------------------------------------------------- the file

class Pack:
    """Named arrays one after another behind a JSON list of them, the whole of it deflated."""

    def __init__(self): self.about, self.arrays, self.hung, self.faces = {}, {}, [], []

    def put(self, name, a, kind):
        self.arrays[name] = np.ascontiguousarray(a, kind)

    def anchors(self, bodies, morphs_):
        """
        A person's own face is worked out where they are met: the places of their body's face, moved by a mixture of morphs.
        Only corners of the base mesh that a face, or something fitted to one, uses take part; here they get their numbers.
        """
        used = np.unique(np.concatenate([self.arrays[n].ravel() for n in self.hung + self.faces]))
        for n in self.hung + self.faces: self.put(n, np.searchsorted(used, self.arrays[n]), "<u2")
        for b, v in bodies.items(): self.put("face@" + b, np.round(v[used] / UNIT), "<i2")
        for name, (i, d) in morphs_.items():
            keep = np.isin(i, used)
            self.put(f"morph.{name}.of", np.searchsorted(used, i[keep]), "<u2")
            self.put(f"morph.{name}.by", np.clip(np.round(d[keep] / 2e-6), -32767, 32767), "<i2")
        self.about["morphs"] = list(morphs_)
        print(f"  {len(used)} anchors, {len(morphs_)} morphs")

    def save(self, path):
        import zlib
        blob, where = bytearray(), {}
        for name, a in self.arrays.items():
            while len(blob) % 4: blob += b"\0"
            where[name] = [a.dtype.str[1:], list(a.shape), len(blob)]
            blob += a.tobytes()
        head = json.dumps({"arrays": where, **self.about}).encode()
        path.write_bytes(b"PPL1" + zlib.compress(len(head).to_bytes(4, "little") + head + bytes(blob), 9))
        print(f"  {path.name}: {path.stat().st_size / 1e6:.2f} MB, {len(blob) / 1e6:.1f} unpacked")


UNIT = 1e-4     # metres to a step of a stored place


def simplified(p, tri, share):
    import meshoptimizer as mo
    out = np.zeros(tri.size, np.uint32)
    n = mo.simplify(out, tri.astype(np.uint32).ravel(), p.astype(np.float32), target_index_count=int(tri.size * share) // 3 * 3, target_error=0.05)
    return out[:n].reshape(-1, 3)


def part(pack, name, kind, corners, uv, metres, faces, uvfaces, weights, hang=None, thin=0.3, opened=None, piece=None):
    """
    One thing worn, or a piece of skin. Places are where the cloth is; a corner is a place, a uv and the piece it is part of.
    corners: per body its places, or (ids, share, off, places) for what is hung on a head. uv has 0 at the top.
    """
    tri, tuv = triangles(faces, faces), triangles(uvfaces, faces)
    p = np.zeros(len(faces), int) if piece is None else np.asarray(piece)
    tp = np.repeat(triangles(np.repeat(p[:, None], 4, 1), faces)[:, :1], 3, 1)
    pairs, inverse = np.unique(np.stack([tri.ravel(), tuv.ravel(), tp.ravel()], 1), axis=0, return_inverse=True)
    t = inverse.reshape(-1, 3)
    if len(pairs) > 65535: raise SystemExit(name + " is too large")
    first = next(iter(corners.values())) if isinstance(corners, dict) else corners[3]
    low = simplified(first[pairs[:, 0]], t, thin)
    pack.put(name + ".place", pairs[:, 0], "<u2")
    pack.put(name + ".uv", np.clip(uv[pairs[:, 1]], 0, 1) * 65535 + 0.5, "<u2")
    if metres is not None: pack.put(name + ".metres", metres[pairs[:, 1]], "<f2")
    if piece is not None and p.any(): pack.put(name + ".piece", pairs[:, 2], "u1")
    pack.put(name + ".tri", t, "<u2")
    pack.put(name + ".low", low, "<u2")
    i, x = four(weights)
    pack.put(name + ".bones", i, "u1")
    pack.put(name + ".share", x, "u1")
    if hang is not None and np.any(hang): pack.put(name + ".hang", np.clip(hang, 0, 1) * 255, "u1")
    if opened is not None: pack.put(name + ".open", np.clip(opened, 0, 1) * 255, "u1")
    if isinstance(corners, dict):
        for b, v in corners.items(): pack.put(f"{name}@{b}", np.round(v / UNIT), "<i2")
    else:
        ids, share, off, _ = corners
        pack.put(name + ".on", ids, "<i4")
        pack.hung.append(name + ".on")
        pack.put(name + ".by", np.round(share * 8192), "<i2")
        pack.put(name + ".off", np.round(off / UNIT), "<i2")
    pack.about.setdefault("parts", {})[name] = {"kind": kind, "bodies": list(corners) if isinstance(corners, dict) else None}
    print(f"  {name}: {len(first)} places, {len(pairs)} corners, {len(t)} and {len(low)} triangles")


def step_pack(base):
    pack = Pack()
    names = MEN + WOMEN
    models = {n: Model.of(base, n) for n in names}
    man = models["man"]
    w, v = man.w, man.v
    pack.about["bones"] = [[x[0], BONE[x[1]] if x[1] else -1] for x in BONES]
    for what, end in (("joints", "____head"), ("ends", "____tail")):
        pack.put(what, np.stack([np.stack([base.joint(models[n].v, x[3] + end) for x in BONES]) for n in names]), "<f4")
    pack.about["bodies"] = names
    pack.about["tall"] = [round(float(models[n].v[: base.skin, 1].max()), 4) for n in names]

    # Skin, only what can be seen of it.
    f = base.faces["body"]
    uvs, ok = skin_uv(base.vt, f[:, :, 1])
    if not ok.all(): print(f"  {(~ok).sum()} faces are on no island")
    beard, moustache, scalp = face_map(man)
    grows = np.stack([scalp, np.maximum(beard, moustache)], 1)
    mid, way = v[f[:, :, 0]].mean(1) / man.k, wear.along_arm(man, v[f[:, :, 0]].mean(1))
    region = man.part
    arm = np.isin(region, ["arm", "forearm"])
    legs = np.isin(region, ["shin", "thigh"])

    def skin(name, keep, thin, face=False):
        q = f[keep]
        places, inverse = np.unique(q[:, :, 0], return_inverse=True)
        u, uinverse, first = None, None, None
        flat = np.concatenate([uvs[keep].reshape(-1, 2).round(6), grows[q[:, :, 0]].reshape(-1, 2)], 1)
        u, uinverse = np.unique(flat, axis=0, return_inverse=True)
        part(pack, name, "face" if face else "skin", {n: models[n].v[places] for n in (names if not face else ["man"])}, u[:, :2], u[:, 2:] if face else None,
             inverse.reshape(-1, 4), uinverse.reshape(-1, 4), w[places], thin=thin)
        if face:
            pack.put(name + ".of", places, "<i4"); pack.faces.append(name + ".of")
            del pack.arrays[name + "@man"]; pack.about["parts"][name]["bodies"] = None
    skin("head", ((region == "head") | (region == "torso")) & ((mid[:, 1] > 1.36) | ((mid[:, 1] > 1.29) & (mid[:, 2] > 0))), .30, True)
    skin("hands", (region == "hand") | (arm & (way > .93)), .22)
    skin("arms", arm & (way > .30) & (way < .97), .35)
    skin("legs", legs & (mid[:, 1] < .66) & (mid[:, 1] > .08), .35)
    skin("feet", (region == "foot") | (legs & (mid[:, 1] < .10)), .25)

    def hung(name, kind, folder, thin, bones=None):
        q, uv, ids, share, off = mh.fitted(base, folder, v)
        x = mh.hung(v, ids, share, off)
        weights = (w[ids] * np.abs(share)[..., None]).sum(1)
        if bones is not None: weights = bones(x, weights)
        part(pack, name, kind, (ids, share, off, x), np.stack([uv[:, 0], 1 - uv[:, 1]], 1), None, q[:, :, 0], q[:, :, 1], weights, thin=thin)

    def only(bone):
        def f_(x, weights):
            out = np.zeros_like(weights); out[:, BONE[bone]] = 1
            return out
        return f_

    def by_eye(x, weights):
        out = np.zeros_like(weights); out[np.arange(len(x)), np.where(x[:, 0] > 0, BONE["eye.L"], BONE["eye.R"])] = 1
        return out

    def by_head(x, weights):
        # Long hair lies on the back: down there it goes with the chest.
        low = np.clip((1.47 - x[:, 1] / man.k) / .10, 0, 1)[:, None] * .75
        out = np.zeros_like(weights); out[:, BONE["head"]] = 1 - low[:, 0]; out[:, BONE["chest"]] = low[:, 0]
        return out
    hung("eyes", "eye", "eyes/low-poly", 1, by_eye)
    hung("lashes", "lash", "eyelashes/eyelashes01", .6)
    for n in BROWS: hung("brow." + n, "brow", "eyebrows/" + n, .6)
    for n, (_, thin) in HAIR.items(): hung("hair." + n, "hair", "hair/" + n, thin, by_head)
    for n in ("beard.short", "beard.full", "beard.long", "moustache", "ring"):
        x, q, uv, ids, share, off = strands(base, n)
        part(pack, n, "hair", (ids, share, off, x), np.stack([uv[:, 0], 1 - uv[:, 1]], 1), None, q, q, (w[ids] * share[..., None]).sum(1), thin=.5)

    for n in ("crop", "page", "loose", "maid"):
        x, q, uv, ids, share, off = combed(base, n)
        part(pack, "hair." + n, "hair", (ids, share, off, x), np.stack([uv[:, 0], 1 - uv[:, 1]], 1), None, q, q, by_head(x, (w[ids] * share[..., None]).sum(1)), thin=.45)

    # What they wear.
    for file in sorted(MADE.glob("*.npz")):
        name = file.stem
        z = np.load(file)
        x, q, t, body = z["x"], z["quads"], z["uvq"], str(z["body"])
        uv = np.stack([z["uv"][:, 0], 1 - z["uv"][:, 1]], 1)
        if bool(z["on_head"]):
            m = models[body]
            # The ears were flat when it was made.
            ids, share, off = wear.fitted_to(m, x)
            part(pack, name, "cloth", (ids, share, off, x), uv, z["metres"], q, t, z["w"], thin=.4, opened=z["open"], piece=z["piece"])
        else:
            for_ = names if name in ("mail", "surcoat", "jack", "hose", "boots", "shoes", "swordbelt", "jackbelt") else MEN if body == "man" else WOMEN
            corners = {n: x if n == body else wear.carry(x, q, models[body], models[n], piece=z["piece"]) for n in for_}
            part(pack, name, "cloth", corners, uv, z["metres"], q, t, z["w"], z["hang"], thin=.33, opened=z["open"], piece=z["piece"])
    pack.anchors({n: models[n].v for n in names}, morphs(base))
    OUT.mkdir(parents=True, exist_ok=True)
    pack.save(OUT / "people.bin")
    print(f"  the folder: {sum(f.stat().st_size for f in OUT.iterdir()) / 1e6:.1f} MB")


def step_look(base, names):
    """Several joined by + are worn over each other."""
    from PIL import Image
    colours = [(.50, .36, .24), (.62, .56, .46), (.30, .36, .46), (.55, .20, .16)]
    for name in names or [f.stem for f in sorted(MADE.glob("*.npz"))]:
        worn = [np.load(MADE / (n + ".npz")) for n in name.split("+")]
        m, on_head = Model.of(base, str(worn[0]["body"])), bool(worn[-1]["on_head"])
        items = [(m.v[: base.skin] + m.pressed()[: base.skin] * on_head, m.tri, (.8, .62, .52))]
        items += [(z["x"], triangles(z["quads"], z["quads"]), colours[i % 4]) for i, z in enumerate(worn)]
        where = dict(middle=(0, 1.5 * m.k, .02), tall=.72, size=(500, 500)) if on_head else dict(middle=(0, .88 * m.k, 0), tall=1.9, size=(500, 900))
        Image.fromarray(np.concatenate([look(items, turn, **where) for turn in (0, .8, np.pi, -1.57)], 1)).save(MADE / (name + ".png"))


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    steps = [args] if args else [["wear"], ["pictures"], ["pack"]]
    base_ = mh.Base()
    for s in steps:
        print(s[0], flush=True)
        if s[0] == "wear": step_wear(base_, s[1:])
        elif s[0] == "pictures": step_pictures(base_)
        elif s[0] == "pack": step_pack(base_)
        elif s[0] == "look": step_look(base_, s[1:])
        else: raise SystemExit("no such step: " + s[0])
