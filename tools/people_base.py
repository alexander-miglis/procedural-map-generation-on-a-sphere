"""What prep-people.py knows of MakeHuman's data: the base mesh, its morph targets, bodies mixed from them, and bones."""

import json
import sys
import urllib.request
import zipfile
from pathlib import Path

import numpy as np

CACHE = Path(next((a[8:] for a in sys.argv if a.startswith("--cache=")), Path(__file__).resolve().parent / ".people-cache"))

MAKEHUMAN = "https://raw.githubusercontent.com/makehumancommunity/makehuman/master/makehuman/data/"
SYSTEM_PACK = "https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip"


def got(name, url):
    """A file of the cache, fetched the first time it is asked for."""
    path = CACHE / name
    if not path.exists():
        path.parent.mkdir(parents=True, exist_ok=True)
        with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "asset-check"}), timeout=60) as r: data = r.read()
        path.write_bytes(data)
    return path


def system_pack():
    """MakeHuman's own skins, hair, eyes and brows, unpacked. Nothing but pictures and text is taken out of the archive."""
    out = CACHE / "system" / "x"
    if out.exists(): return out
    with zipfile.ZipFile(got("system/pack.zip", SYSTEM_PACK)) as z:
        for i in z.infolist():
            p = i.filename
            if i.is_dir() or p.rsplit(".", 1)[-1].lower() not in ("png", "jpg", "obj", "mhclo", "mhmat", "json", "txt"): continue
            if p.startswith("/") or ".." in p.split("/") or ":" in p or "\\" in p: raise SystemExit("will not unpack " + p)
            (out / p).parent.mkdir(parents=True, exist_ok=True)
            (out / p).write_bytes(z.read(i))
    return out


# ---------------------------------------------------------------- the base mesh


class Base:
    """MakeHuman's mesh: 13380 corners of skin, then helpers that lie over it (a body suit, a skirt, a cap of hair, eyes)."""

    def __init__(self):
        v, vt, faces, group = [], [], {}, None
        for line in open(got("mh/base.obj", MAKEHUMAN + "3dobjs/base.obj")):
            p = line.split()
            if not p: continue
            if p[0] == "v": v.append([float(x) for x in p[1:4]])
            elif p[0] == "vt": vt.append([float(x) for x in p[1:3]])
            elif p[0] == "g": group = p[1]
            elif p[0] == "f":
                q = [tuple(int(x) - 1 for x in c.split("/")[:2]) for c in p[1:]]
                if len(q) == 3: q.append(q[2])
                faces.setdefault(group, []).append(q)
        self.v, self.vt = np.array(v), np.array(vt)
        self.faces = {g: np.array(f) for g, f in faces.items()}    # n, 4 corners, (place, uv)
        self.skin = 13380
        rig = json.load(open(got("mh/default.mhskel", MAKEHUMAN + "rigs/default.mhskel")))
        self.joints = {k: np.array(i) for k, i in rig["joints"].items()}
        self.bones = rig["bones"]
        self.weights = json.load(open(got("mh/default_weights.mhw", MAKEHUMAN + "rigs/default_weights.mhw")))["weights"]

    def joint(self, v, name):
        return v[self.joints[name]].mean(0)


def target(name):
    """A morph target: which corners it moves, and how far (decimetres)."""
    if name not in target.kept:
        rows = [l.split() for l in open(got(f"targets/{name}.target", f"{MAKEHUMAN}targets/{name}.target")) if l.strip() and l[0] != "#"]
        target.kept[name] = (np.array([int(r[0]) for r in rows], int), np.array([[float(x) for x in r[1:4]] for r in rows]).reshape(-1, 3))
    return target.kept[name]


target.kept = {}


def morph(v, mix):
    v = v.copy()
    for name, w in mix.items():
        if abs(w) < 1e-6: continue
        i, d = target(name)
        v[i] += d * w
    return v


# ---------------------------------------------------------------- bodies

def macro(sex, ages, muscle=0.0, weight=0.0, height=0.0, ideal=0.0, race=(1, 0, 0)):
    """
    The targets MakeHuman's own sliders would mix. ages: how much of child, young and old.
    muscle, weight and height run from -1 to 1.
    """
    mix = {}

    def split(x, low, mid, high): return [(low, max(0, -x)), (mid, 1 - abs(x)), (high, max(0, x))]

    for age, a in ages.items():
        for r, w in zip(("caucasian", "asian", "african"), race):
            if w: mix[f"macrodetails/{r}-{sex}-{age}"] = a * w
        for m, wm in split(muscle, "minmuscle", "averagemuscle", "maxmuscle"):
            for f, wf in split(weight, "minweight", "averageweight", "maxweight"):
                w = a * wm * wf
                if w <= 0: continue
                mix[f"macrodetails/universal-{sex}-{age}-{m}-{f}"] = w
                if height: mix[f"macrodetails/height/{sex}-{age}-{m}-{f}-{'max' if height > 0 else 'min'}height"] = w * abs(height)
                if ideal: mix[f"macrodetails/proportions/{sex}-{age}-{m}-{f}-idealproportions"] = w * ideal
    return mix


BODIES = {
    "man": macro("male", {"young": 0.75, "old": 0.25}, 0.15, 0.0, ideal=0.5),
    "lean": macro("male", {"young": 0.9, "old": 0.1}, -0.1, -0.45, ideal=0.4),
    "strong": macro("male", {"young": 0.7, "old": 0.3}, 0.75, 0.25, ideal=0.5),
    "stout": {**macro("male", {"young": 0.45, "old": 0.55}, -0.1, 1.0), "stomach/stomach-tone-decr": 0.7, "stomach/stomach-pregnant-incr": 0.35},
    "oldman": macro("male", {"old": 1}, -0.45, -0.25),
    "woman": macro("female", {"young": 0.8, "old": 0.2}, 0.0, 0.0, ideal=0.5),
    "slim": macro("female", {"young": 1}, -0.1, -0.4, ideal=0.5),
    "matron": macro("female", {"young": 0.45, "old": 0.55}, 0.0, 0.85),
    "oldwoman": macro("female", {"old": 1}, -0.4, -0.1),
    "boy": macro("male", {"child": 1}, 0, -0.1),
    "girl": macro("female", {"child": 1}, 0, -0.1),
}


def body(base, name):
    """The mesh of a body in metres, standing on y = 0."""
    v = morph(base.v, BODIES[name]) * 0.1
    v[:, 1] -= v[: base.skin, 1].min()
    return v

# ---------------------------------------------------------------- bones

# One skeleton for everybody, much plainer than MakeHuman's: which of its bones each of ours stands for, and where ours turns.
BONES = [
    ("hips", None, "pelvis.L pelvis.R root", "root"),
    ("spine1", "hips", "spine05 spine04", "spine04"),
    ("spine2", "spine1", "spine03 spine02", "spine02"),
    ("chest", "spine2", "spine01 breast.L breast.R", "spine01"),
    ("neck", "chest", "neck01 neck02", "neck01"),
    ("head", "neck", "neck03 head levator* oris03* oris04* oris05 oris06 oculi* risorius* temporalis* special* orbicularis04*", "head"),
    ("jaw", "head", "jaw oris01 oris02 oris06.* oris07* tongue*", "jaw"),
    ("eye.L", "head", "eye.L", "eye.L"), ("eye.R", "head", "eye.R", "eye.R"),
    ("lids", "head", "orbicularis03*", "eye.L"),
]
for _s in ".L", ".R":
    BONES += [("clavicle" + _s, "chest", f"clavicle{_s}", "clavicle" + _s),
              ("arm" + _s, "clavicle" + _s, f"shoulder01{_s} upperarm01{_s}", "upperarm01" + _s),
              ("armturn" + _s, "arm" + _s, f"upperarm02{_s}", "upperarm02" + _s),
              ("forearm" + _s, "arm" + _s, f"lowerarm01{_s}", "lowerarm01" + _s),
              ("wristturn" + _s, "forearm" + _s, f"lowerarm02{_s}", "lowerarm02" + _s),
              ("hand" + _s, "forearm" + _s, f"wrist{_s} metacarpal1{_s} metacarpal2{_s} metacarpal3{_s} metacarpal4{_s}", "wrist" + _s),
              ("thigh" + _s, "hips", f"upperleg01{_s} upperleg02{_s}", "upperleg01" + _s),
              ("shin" + _s, "thigh" + _s, f"lowerleg01{_s} lowerleg02{_s}", "lowerleg01" + _s),
              ("foot" + _s, "shin" + _s, f"foot{_s}", "foot" + _s),
              ("toes" + _s, "foot" + _s, f"toe*{_s}", "toe2-1" + _s)]
    for _f in range(1, 6):
        for _k in range(1, 4):
            BONES.append((f"finger{_f}{_k}{_s}", f"finger{_f}{_k - 1}{_s}" if _k > 1 else "hand" + _s, f"finger{_f}-{_k}{_s}", f"finger{_f}-{_k}{_s}"))
BONE = {b[0]: i for i, b in enumerate(BONES)}


def bone_weights(base):
    """Of every corner of the base mesh, a row for our bones."""
    from fnmatch import fnmatchcase
    w = np.zeros((len(base.v), len(BONES)))
    for name, pairs in base.weights.items():
        # The most particular pattern wins: oris06.L hangs from the jaw and oris06 from the skull.
        fits = [(name == p, len(p), i) for i, b in enumerate(BONES) for p in b[2].split() if fnmatchcase(name, p)]
        if not fits: raise SystemExit("nobody takes " + name)
        for i, x in pairs: w[i, max(fits)[2]] += x
    return w / np.maximum(w.sum(1, keepdims=True), 1e-9)


def four(w):
    """The four strongest bones of each corner: indices and weights in 255ths that add up."""
    i = np.argsort(-w, 1)[:, :4]
    x = np.take_along_axis(w, i, 1)
    x = x / np.maximum(x.sum(1, keepdims=True), 1e-9)
    q = np.floor(x * 255).astype(int)
    q[:, 0] += 255 - q.sum(1)
    return i.astype(np.uint8), q.astype(np.uint8)


# ---------------------------------------------------------------- the skin

def regions(base, w):
    """For every face of the skin, which part of a person it belongs to."""
    f = base.faces["body"][:, :, 0]
    groups = {
        "head": ["head", "jaw", "neck", "lids", "eye.L", "eye.R"],
        "torso": ["hips", "spine1", "spine2", "chest", "clavicle.L", "clavicle.R"],
        "arm": ["arm.L", "arm.R", "armturn.L", "armturn.R"], "forearm": ["forearm.L", "forearm.R", "wristturn.L", "wristturn.R"],
        "hand": [b[0] for b in BONES if b[0].startswith(("hand", "finger"))],
        "thigh": ["thigh.L", "thigh.R"], "shin": ["shin.L", "shin.R"], "foot": ["foot.L", "foot.R", "toes.L", "toes.R"]}
    share = np.stack([w[f][:, :, [BONE[b] for b in bs]].sum((1, 2)) for bs in groups.values()], 1)
    return np.array(list(groups))[share.argmax(1)]

# ---------------------------------------------------------------- what is fitted to the head

def fitted(base, folder, v):
    """
    Something of MakeHuman's own that comes with a note of which corners of the base mesh it hangs on.
    Gives its faces (place, uv), its uvs, the three corners and weights of every place, and how far it stands off them on this body.
    """
    note = next((system_pack() / folder).glob("*.mhclo"))
    ids, share, off, scale, reading, obj = [], [], [], {}, False, None
    for line in open(note, encoding="utf-8", errors="replace"):
        p = line.split()
        if not p or p[0] == "#": continue
        if p[0].endswith("_scale"): scale["xyz".index(p[0][0])] = (int(p[1]), int(p[2]), float(p[3]))
        elif p[0] == "obj_file": obj = p[1]
        elif p[0] == "verts": reading = True
        elif reading and p[0].isdigit():
            if len(p) == 1:
                ids.append([int(p[0])] * 3); share.append([1, 0, 0]); off.append([0, 0, 0])
            elif len(p) >= 9:
                ids.append([int(x) for x in p[:3]]); share.append([float(x) for x in p[3:6]]); off.append([float(x) for x in p[6:9]])
    ids, share, off = np.array(ids), np.array(share), np.array(off)
    size = np.array([abs(v[a, k] - v[b, k]) / d for k, (a, b, d) in sorted(scale.items())]) if len(scale) == 3 else np.full(3, 0.1)
    uv, faces = [], []
    for line in open(note.parent / obj):
        p = line.split()
        if not p: continue
        if p[0] == "vt": uv.append([float(x) for x in p[1:3]])
        elif p[0] == "f":
            q = [tuple(int(x) - 1 for x in c.split("/")[:2]) for c in p[1:]]
            faces.append(q + [q[2]] if len(q) == 3 else q)
    return np.array(faces), np.array(uv), ids, share, off * size


def hung(v, ids, share, off):
    return (v[ids] * share[..., None]).sum(1) + off
