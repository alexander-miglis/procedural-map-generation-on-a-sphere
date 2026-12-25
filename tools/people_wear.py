"""
What prep-people.py dresses people in. Everything is cut to one body, let fall on it by the cloth simulation, and carried
over to the other bodies afterwards; the folds between the corners go into a picture.

Heights are given for somebody 1.7 m tall and scaled to the body in question.
"""

import numpy as np
from scipy.spatial import cKDTree

from people_base import BONE, BONES, body, bone_weights, regions, target
from people_cloth import Obstacle, across, drape, edges, loops, normals, raster, smooth, subdivide, triangles

# What a face of a garment is, so that sleeves can be of another colour, or left off, and skirts be cut to any length.
RIGHT, LEFT, SLEEVE, TURNED, SKIRT = 0, 1, 2, 10, 16       # sleeves in eighths of the arm; two to a row of the skirt


class Cloth:
    """
    A garment as it is cut: quads over places (corners in space), each with a uv of its own for the baked folds and
    one in metres for the weave.
    """

    def __init__(self, v, quads, uv, metres, uvq, w, hang, piece=None):
        self.v, self.quads, self.uv, self.metres, self.uvq = v, np.asarray(quads), uv, metres, np.asarray(uvq)
        self.w, self.hang = w, hang          # weights of our bones; how much it hangs free of them, 0 to 1
        self.piece = np.zeros(len(self.quads), int) if piece is None else np.asarray(piece)

    def finer(self):
        """The same with every quad in four."""
        q, f = subdivide(len(self.v), self.quads)
        t, g = subdivide(len(self.uv), self.uvq)
        return Cloth(self.v[f].mean(1), q, self.uv[g].mean(1), self.metres[g].mean(1), t, self.w[f].mean(1), self.hang[f].mean(1), np.tile(self.piece, 4))


class Model:
    """A body with everything one wants to know of it to dress it."""
    kept = {}

    def __init__(self, base, name):
        self.base, self.name, self.v = base, name, body(base, name)
        self.w = bone_weights(base)
        self.skin = base.faces["body"][:, :, 0]
        self.tri = triangles(self.skin)
        self.k = self.v[: base.skin, 1].max() / 1.7
        self.part = regions(base, self.w)
        # The height, for somebody of 1.7 m, just under the chin: where the profile goes in the most.
        s = self.v[: base.skin]
        mid = s[(np.abs(s[:, 0]) < 0.012) & (s[:, 2] > 0)]
        ys = np.arange(1.40, 1.55, 0.003) * self.k
        out = np.array([mid[np.abs(mid[:, 1] - y) < 0.006, 2].max(initial=0) for y in ys])
        self.chin = ys[np.argmax(out[4:] - out[:-4]) + 2] / self.k
        self.n = normals(self.v, self.tri)

    @staticmethod
    def of(base, name):
        if name not in Model.kept: Model.kept[name] = Model(base, name)
        return Model.kept[name]

    def joint(self, name): return self.base.joint(self.v, name + "____head")

    def pressed(self):
        """How the ears move when something is worn over them: most of the way to the skull."""
        move = np.zeros_like(self.v)
        for side, one in (("l", 1), ("r", -1)):
            i = np.unique(np.concatenate([target(f"ears/{side}-ear-{t}")[0] for t in ("scale-incr", "wing-incr")]))
            i = i[i < self.base.skin]
            x = self.v[i, 0] * one
            flat = np.quantile(x, 0.12)
            move[i, 0] = -one * 0.78 * np.maximum(x - flat, 0)
        return move

    def turned(self, down=0.62, close=0.0):
        """
        The body with its arms hanging, and for every corner the matrix that took it there: what lies on the shoulders
        is let fall on arms as they are nearly all the time, and taken back to how the body was made after that.
        """
        m = np.tile(np.eye(4), (len(BONES), 1, 1))
        for s, side in ((".L", 1), (".R", -1)):
            at = self.joint("upperarm01" + s)
            c, d = np.cos(-side * down), np.sin(-side * down)
            r = np.array([[c, -d, 0], [d, c, 0], [0, 0, 1]])
            t = np.eye(4)
            t[:3, :3], t[:3, 3] = r, at - r @ at
            for b in [("arm" + s), ("armturn" + s), ("forearm" + s), ("wristturn" + s), ("hand" + s)] + [x[0] for x in BONES if x[0].startswith("finger") and x[0].endswith(s)]:
                m[BONE[b]] = t
        each = np.einsum("ij,jkl->ikl", self.w, m)
        v = np.einsum("ikl,il->ik", each[:, :3, :3], self.v) + each[:, :3, 3]
        return v, m


def back(x, w, m):
    """Undoes the matrices m of bones for places weighted by w."""
    each = np.linalg.inv(np.einsum("ij,jkl->ikl", w, m))
    return np.einsum("ikl,il->ik", each[:, :3, :3], x) + each[:, :3, 3]


# ---------------------------------------------------------------- rims

def evened(p):
    """The places of a closed ring, the same way round but evenly spaced, beginning where they did."""
    q = np.concatenate([p, p[:1]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    t = np.arange(len(p)) / len(p) * s[-1]
    return np.stack([np.interp(t, s, q[:, k]) for k in range(3)], 1)


def neat(p, onto, rounds=8):
    """A ragged rim made a smooth one: evened, and pressed onto the plane (point, normal), or whatever else, it was meant to be cut by."""
    press = onto if callable(onto) else lambda p: p - ((p - onto[0]) @ onto[1])[:, None] * onto[1]
    for _ in range(rounds):
        p = evened(p)
        p = press(p * 0.5 + (np.roll(p, 1, 0) + np.roll(p, -1, 0)) * 0.25)
    return evened(p)


def inside(x, quads, piece, thick=0.003):
    """Puts what is turned in back behind the cloth it belongs to, where a curve or another body brought it out in front."""
    turned = np.asarray(piece) == TURNED
    if not turned.any() or turned.all(): return x
    mine = np.ones(len(x), bool)
    mine[np.unique(quads[~turned])] = False
    mine &= np.isin(np.arange(len(x)), quads[turned])
    at, n = Obstacle(x, triangles(quads[~turned])).near(x[mine])
    x = x.copy()
    x[mine] -= n * np.clip(((x[mine] - at) * n).sum(1) + thick, 0, 0.03)[:, None]
    return x


def unrolled(c, x, cuffs, rings=9, least=0.005):
    """
    A sleeve longer than the arm slides up it in rings, and now and then the last of them slides up over the one before:
    then the cuff shows its wrong side. Here every ring lies at least a little further down the arm than the one above it.
    """
    e = edges(c.quads)
    e = np.concatenate([e, e[:, ::-1]])
    x = x.copy()
    for rim in cuffs:
        far = np.full(len(x), 99)
        far[rim] = 0
        for k in range(rings): far[e[(far[e[:, 0]] == k) & (far[e[:, 1]] == 99), 1]] = k + 1
        middle = [x[far == k].mean(0) for k in range(rings + 1)]
        down = middle[rings // 2] - middle[rings]
        down /= np.linalg.norm(down)
        for k in range(rings - 3, -1, -1):
            up = e[(far[e[:, 0]] == k) & (far[e[:, 1]] == k + 1)]
            count = np.bincount(up[:, 0], minlength=len(x))
            on = np.nonzero(count)[0]
            above = np.stack([np.bincount(up[:, 0], x[up[:, 1], i], len(x))[on] / count[on] for i in range(3)], 1)
            along, before = x[on] @ down, above @ down
            along = np.maximum(along, before + least)
            along += 0.6 * (along.mean() - along)
            # Round the arm it goes mostly as the ring above it does, or it would cross itself where it was folded over.
            def across(p):
                off = p - p.mean(0)
                return off - (off @ down)[:, None] * down
            mid = x[on].mean(0)
            x[on] = mid + (along - mid @ down)[:, None] * down + 0.25 * across(x[on]) + 0.75 * across(above)
    return x


def turned_in(c, x, rings, thick=0.004, deep=0.018, piece=TURNED):
    """Turns the edge of the cloth in, so that it has some thickness where one can look into it."""
    n = normals(x, triangles(c.quads))
    for ring in rings:
        ring = np.array(ring)
        m = len(ring)
        # Away from the cloth, along it: from the middle of the ring's neighbours further in.
        e = edges(c.quads)
        inner = np.zeros((len(x), 3)); count = np.zeros(len(x))
        on = np.zeros(len(x), bool); on[ring] = True
        for a, b in ((0, 1), (1, 0)):
            k = on[e[:, a]] & ~on[e[:, b]]
            np.add.at(inner, e[k, a], x[e[k, b]] - x[e[k, a]]); np.add.at(count, e[k, a], 1)
        way = inner[ring]
        way = way + np.roll(way, 1, 0) + np.roll(way, -1, 0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
        first = len(c.v)
        for r, (t, d) in enumerate(((thick, -0.001), (thick, deep))):
            p = x[ring] - n[ring] * t + way * d
            x = np.concatenate([x, p]); c.v = np.concatenate([c.v, p])
            c.w = np.concatenate([c.w, c.w[ring]]); c.hang = np.concatenate([c.hang, c.hang[ring]])
        # In the picture the turned-in part is a point on the rim.
        uvof = np.zeros(len(c.v), int); uvof[c.quads.ravel()] = c.uvq.ravel()
        uv0 = len(c.uv)
        c.uv = np.concatenate([c.uv, c.uv[uvof[ring]], c.uv[uvof[ring]]])
        me = c.metres[uvof[ring]]
        c.metres = np.concatenate([c.metres, me + [0, 0.004], me + [0, 0.022]])
        k = np.arange(m); j = (k + 1) % m
        rows = [ring, first + k, first + m + k]; uvs = [uvof[ring], uv0 + k, uv0 + m + k]
        # Which way round the ring runs decides which side of it is seen: the edge looks away from the cloth.
        edge = np.cross(x[rows[0][k]] - x[rows[0][j]], x[rows[1][k]] - x[rows[0][j]])
        turn = slice(None) if (edge * way).sum() < 0 else slice(None, None, -1)
        for r in range(2):
            c.quads = np.concatenate([c.quads, np.stack([rows[r][j], rows[r][k], rows[r + 1][k], rows[r + 1][j]], 1)[:, turn]])
            c.uvq = np.concatenate([c.uvq, np.stack([uvs[r][j], uvs[r][k], uvs[r + 1][k], uvs[r + 1][j]], 1)[:, turn]])
        c.piece = np.concatenate([c.piece, np.full(2 * m, piece)])
    return inside(x, c.quads, c.piece)


# ---------------------------------------------------------------- coats, gowns, habits

def ups_and_downs(n, seed, waves):
    """A line round a rim that comes back to where it began: a few waves of random height and place."""
    rng = np.random.default_rng(seed)
    a = np.arange(n) / n * 2 * np.pi
    return sum(rng.uniform(0.5, 1) * np.sin(k * a + rng.uniform(0, 7)) for k in waves) / len(waves) ** 0.5


ARMS = [BONE[b + s] for b in ("arm", "armturn", "forearm", "wristturn", "hand") for s in (".L", ".R")]


def along_arm(m, p):
    """0 at the shoulder, a half at the elbow, 1 at the wrist, for the arm on whichever side p is."""
    s, e, w = (m.joint(j + ".L") for j in ("upperarm01", "lowerarm01", "wrist"))
    q = p * [0, 1, 1] + np.abs(p) * [1, 0, 0]
    up, down = e - s, w - e
    return np.where((q - e) @ down > 0, 0.5 + 0.5 * ((q - e) @ down) / (down @ down), np.minimum(0.5, 0.5 * ((q - s) @ up) / (up @ up)))


def plain(m):
    """The skin without its small forms, but nowhere inside the real one."""
    v = m.v[: m.base.skin]
    n = normals(v, m.tri)
    # Nipples first: they are not to show through wool.
    e = edges(m.skin)
    long, count = np.zeros(len(v)), np.zeros(len(v))
    for i in (0, 1): np.add.at(long, e[:, i], np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1)); np.add.at(count, e[:, i], 1)
    s_ = m.joint("upperarm01.L")
    where = (np.abs(v[:, 0]) < s_[0] * 0.85) & (v[:, 1] < s_[1] - 0.06 * m.k) & (v[:, 1] > 1.09 * m.k) & (n[:, 2] > 0.3)
    long = np.where(where, long / np.maximum(count, 1), 9)
    d = np.min([np.linalg.norm(v - v[np.argmin(np.where(v[:, 0] * side > 0, long, 9))], axis=1) for side in (-1, 1)], 0)
    s = v = smooth(v, m.skin, 120, keep=1 - np.clip(1.5 - d / 0.026, 0, 1))
    for _ in range(3):
        s = smooth(s, m.skin, 6)
        n = normals(s, m.tri)
        s = s + n * smooth(np.maximum(((v - s) * n).sum(1, keepdims=True), 0), m.skin, 1)
    arms = np.clip(m.w[: m.base.skin, ARMS].sum(1, keepdims=True) * 2 - 0.5, 0, 1)
    return v * arms + s * (1 - arms)


def unpoled(v, quads, uvq, where, wide=0.026):
    """
    The skin has its corners in a dozen close rings round each nipple. Cloth has not, and the simulation makes a knot of
    them: all within a small circle becomes one place, with the first ring outside it joined to that.
    """
    e = edges(quads)
    count = np.bincount(e.ravel(), minlength=len(v))
    beside = [[] for _ in range(len(v))]
    for i, j in e.tolist(): beside[i].append(j); beside[j].append(i)
    quads, uvq, gone = quads.copy(), uvq.copy(), np.zeros(len(quads), bool)
    long = np.zeros(len(v))
    for i in (0, 1): np.add.at(long, e[:, i], np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1))
    long = np.where(where, long / np.maximum(count, 1), 9)
    poles = [np.argmin(np.where(v[:, 0] * side > 0, long, 9)) for side in (-1, 1)]
    for pole in poles:
        ring, seen = [pole], {pole}
        while True:
            ring = list({j for i in ring for j in beside[i]} - seen)
            if np.linalg.norm(v[ring] - v[pole], axis=1).mean() > wide: break
            seen.update(ring)
        inside = np.isin(quads, list(seen))
        uv0 = uvq[quads == pole][0]
        many = inside.sum(1)
        gone |= many >= 3
        for f in np.nonzero(many == 2)[0]:
            # Turned so that the two that go are the last two.
            r = next(r for r in range(4) if inside[f, (r + 2) % 4] and inside[f, (r + 3) % 4])
            quads[f], uvq[f] = np.roll(quads[f], -r), np.roll(uvq[f], -r)
            quads[f, 2:], uvq[f, 2:] = pole, uv0
        one = inside & (many == 1)[:, None]
        quads[one], uvq[one] = pole, uv0
    return quads, uvq, ~gone, poles


def coat(m, waist=1.03, hem=0.06, rows=15, neck=1.462, tilt=0.55, bow=0.0, collar=0.004, sleeve=1.0, wide=0.0, ease=0.020, flare=0.09, longer=1.20, fold=1.0, seed=1,
         belt=True, steps=240, stiff=1.0, spare=0.03, hips=0.045):
    """
    Whatever is pulled over the head: a tunic, a gown, a habit, a coat of mail.

    neck     how high at the neck, and by tilt lower in front than behind
    bow      how much a low neck is rounded: a plane cuts a breast square
    collar   how far off the skin it is there: more for what goes over a shirt
    sleeve   how far down the arm it goes, 1 to the wrist and 0 none
    wide     how much the sleeves widen towards the hand, metres
    ease     how far it is cut off the body, metres
    flare    how much further the skirt stands off at the hem than at the waist
    longer   how much longer the sleeves are than the arms: they lie in rings
    """
    base, v, k = m.base, m.v, m.k
    waist, hem, neck = waist * k, hem * k, neck * k
    nz = m.joint("neck01")[2]
    above = lambda p: p[..., 1] + tilt * (p[..., 2] - nz) - bow * np.minimum(p[..., 0] ** 2, 0.02) - neck
    under = lambda p: above(p) < 0
    quads = m.skin
    middle = v[quads].mean(1)
    arm_ = np.isin(m.part, ["arm", "forearm", "hand"])
    keep = np.isin(m.part, ["torso", "head", "arm"]) & (middle[:, 1] > waist) & under(v[quads]).all(1)
    keep |= arm_
    way = along_arm(m, middle)
    keep &= ~arm_ | (along_arm(m, v[quads].reshape(-1, 3)).reshape(-1, 4).max(1) < max(sleeve, 0.08) + 0.01)
    f = base.faces["body"].copy()
    breast = (np.abs(v[:, 0]) < m.joint("upperarm01.L")[0] * 0.85) & (v[:, 1] < m.joint("upperarm01.L")[1] - 0.06 * k) & (v[:, 1] > waist + 0.06 * k) & (v[:, 2] > 0) & (np.arange(len(v)) < base.skin)
    f[:, :, 0], f[:, :, 1], whole, poles = unpoled(v, f[:, :, 0], f[:, :, 1], breast)
    keep &= whole
    f = f[keep]
    places, inverse = np.unique(f[:, :, 0], return_inverse=True)
    uvs, uvinverse = np.unique(f[:, :, 1], return_inverse=True)
    q, t = inverse.reshape(-1, 4), uvinverse.reshape(-1, 4)
    uv = base.vt[uvs]
    solid = np.linalg.norm(np.cross(v[places][q[:, 2]] - v[places][q[:, 0]], v[places][q[:, 3]] - v[places][q[:, 1]]), axis=1).sum()
    a, b, c_, d = (uv[t[:, i]] for i in range(4))
    flat = np.abs((c_ - a)[:, 0] * (d - b)[:, 1] - (c_ - a)[:, 1] * (d - b)[:, 0]).sum()
    piece = np.where(arm_[keep], SLEEVE + np.clip((way[keep] * 8).astype(int), 0, 7), np.where(middle[keep, 0] < 0, RIGHT, LEFT))
    c = Cloth(v[places].copy(), q, uv, uv * np.sqrt(solid / flat), t, m.w[places], np.zeros(len(places)), piece)

    # The rims as a tailor would cut them, not as the faces of the body happen to run.
    rim = loops(c.quads)
    at_waist = min(rim, key=lambda l: abs(c.v[l][:, 1].mean() - waist) + (len(l) < 12))
    at_neck = max(rim, key=lambda l: c.v[l][:, 1].mean() - np.abs(c.v[l][:, 0]).mean())
    cuffs = [l for l in rim if l is not at_waist and l is not at_neck]
    c.v[at_neck] = neat(c.v[at_neck], lambda p: p - (above(p) / (1 + tilt * tilt))[:, None] * np.array([0, 1, tilt]), 6)
    c.v[at_waist] = neat(c.v[at_waist], (np.array([0, waist, 0]), np.array([0, 1.0, 0])), 6)
    s_, e_, w_ = (m.joint(j + ".L") for j in ("upperarm01", "lowerarm01", "wrist"))
    for l in cuffs:
        side = np.sign(c.v[l][:, 0].mean()) * np.array([1, 0, 0]) + [0, 1, 1]
        a = max(sleeve, 0.04)
        at, n = (s_ + (e_ - s_) * a * 2, e_ - s_) if a < 0.5 else (e_ + (w_ - e_) * (a * 2 - 1), w_ - e_)
        c.v[l] = neat(c.v[l], (at * side, n * side / np.linalg.norm(n)), 5)
    held = np.zeros(len(c.v))
    for l in rim: held[l] = 1
    c.v = smooth(c.v, c.quads, 6, keep=held)
    n = normals(c.v, triangles(c.quads))
    room = np.full(len(c.v), ease)
    room[at_neck] = collar
    c.v = c.v + n * room[:, None]
    if wide > 0:
        # Away from the middle of the arm, more and more towards the hand.
        a = along_arm(m, c.v)
        side = np.where(c.v[:, :1] > 0, 1, -1) * [1, 0, 0] + [0, 1, 1]
        axis = np.where(a[:, None] < 0.5, s_ + (e_ - s_) * a[:, None] * 2, e_ + (w_ - e_) * (a[:, None] * 2 - 1)) * side
        out = c.v - axis
        out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
        c.v += out * (wide * np.clip((a - 0.35) / 0.65, 0, 1) ** 1.3 * np.clip(c.w[:, ARMS].sum(1) * 2 - 0.6, 0, 1))[:, None]
    for l in cuffs + [at_neck]:
        for _ in range(3): c.v[l] = evened(c.v[l] * 0.5 + (np.roll(c.v[l], 1, 0) + np.roll(c.v[l], -1, 0)) * 0.25)
    c.v = smooth(c.v, c.quads, 22, keep=held)
    c.v[at_waist, 1] = waist
    # All of it has slid along the skin, most at the rims: it moves with what it lies on now.
    c.w = nearest_weights(m, c.v, v[: base.skin], count=8)
    # A sleeve that hangs over the fingers does not move with each of them, and with the hand only by half.
    for s in ".L", ".R":
        fingers = [i for name, i in BONE.items() if name.startswith("finger") and name.endswith(s)]
        held_ = c.w[:, fingers].sum(1) + c.w[:, BONE["hand" + s]]
        c.w[:, fingers] = 0
        c.w[:, BONE["hand" + s]] = held_ / 2
        c.w[:, BONE["wristturn" + s]] += held_ / 2
    c.uv = np.stack([c.uv[:, 0] / 0.76, 0.42 + 0.58 * (c.uv[:, 1] - 0.55) / 0.43], 1)
    hip = np.array([c.v[at_waist, 0].mean(), c.v[at_waist, 2].mean()])
    drop = np.linspace(0, 1, rows)
    heights = waist + (hem - waist) * drop
    out = hips * np.minimum(1, drop * (waist - hem) / 0.12) + flare * drop
    wave = ups_and_downs(len(at_waist), seed, (5, 7, 8, 11)) * 0.30 * fold
    skirt(c, at_waist, heights, [r * (1 + wave * np.sqrt(d))[:, None] for r, d in zip(out, drop)], hip)

    fine = c.finer()
    # Smoothed a little: nobody sees through a tunic what is under it.
    body_ = Obstacle(plain(m), m.tri)
    y = fine.v[:, 1]
    arms = fine.w[:, ARMS].sum(1)
    most = np.full(len(fine.v), 9.0)
    if belt: most[(np.abs(y - waist) < 0.022) & (arms < 0.3)] = 0.010
    if sleeve >= 1 and wide == 0: most[along_arm(m, fine.v) * (arms > 0.5) > 0.94] = 0.010
    # The neck is sewn: it stays where it was put.
    sewn = np.linalg.norm(fine.v[:, None] - c.v[at_neck][None], axis=2).min(1) < 0.006
    if (sleeve >= 1 or sleeve == 0) and wide == 0:
        # So are the cuffs, and what the sleeves are too long lies in rings above them.
        for l in cuffs: sewn |= np.linalg.norm(fine.v[:, None] - c.v[l][None], axis=2).min(1) < 0.004
    if belt:
        # Drawn in by the belt, and held up by it.
        girt = np.linalg.norm(fine.v[:, None] - c.v[at_waist][None], axis=2).min(1) < 0.006
        at, way_ = body_.near(fine.v[girt])
        round_ = np.arctan2(at[:, 0] - hip[0], at[:, 2] - hip[1])
        gather = np.sin(17 * round_ + 1.3 * np.sin(3 * round_ + seed)) * (0.6 + 0.4 * np.sin(5 * round_ + seed))
        fine.v[girt] = at + way_ * (0.010 + 0.006 * gather)[:, None]
        fine.v[girt, 1] = waist
        sewn |= girt
        ring = np.array(at_waist)
        below = np.arange(len(places), len(c.v)).reshape(rows - 1, -1)
        long = np.cumsum(np.linalg.norm(np.diff(np.concatenate([c.v[ring][None], c.v[below]]), axis=0), axis=2), 0)
        held_up = (np.stack([np.broadcast_to(ring, below.shape).ravel(), below.ravel()], 1), long.ravel(), np.full(below.size, 1e-9), np.full(below.size, -1.0))
    else: held_up = None
    arm = (w_ - s_) / np.linalg.norm(w_ - s_)

    def more(p, d):
        # Sleeves are cut longer than the arm, so that they lie in rings above the wrist; the back and breast have a little to spare.
        on = np.clip((np.abs(p[:, 0]) - s_[0] - 0.01) / 0.05, 0, 1) * (p[:, 1] > waist)
        side = np.where(p[:, 0] > 0, 1, -1)
        along = np.abs(d @ (arm * [1, 0, 0]) * side + d @ (arm * [0, 1, 1]))
        body2 = 1 + (0.02 + spare * d[:, 1] ** 2) * (p[:, 1] > waist)
        # It is as wide at the belt as over the breast, and gathered there.
        if belt: body2 += 0.20 * (1 - d[:, 1] ** 2) * np.exp(-((p[:, 1] - waist) / (0.11 * k)) ** 2)
        return body2 * (1 - on) + on * (1 + (longer - 1) * along ** 2 + 0.02)

    rough = np.random.default_rng(seed).normal(0, 0.0025, (len(fine.v), 1)) * normals(fine.v, triangles(fine.quads)) * ~sewn[:, None]
    x = drape(fine.v + rough, fine.quads, fine.v, body_, least=0.005, most=most, more=held_up, steps=steps, ease=more, seed=seed, grip=np.where(y > waist, 0.35, 0.12),
              bend=2e-5 / stiff, pin=np.nonzero(sewn)[0])
    if poles is not None:
        # Whatever was left of the knots.
        d = np.linalg.norm(fine.v[:, None] - v[poles][None], axis=2).min(1)
        x = smooth(x, fine.quads, 25, keep=1 - np.clip(1.6 - d / 0.035, 0, 1))
    picture = bake(c, x[: len(c.v)], fine, x)
    x = x[: len(c.v)]
    if cuffs and longer > 1 and wide == 0: x = unrolled(c, x, cuffs)
    open_ = openness(c, x, body_)
    x = turned_in(c, x, [at_neck] + cuffs, deep=0.018 if wide == 0 else 0.008)
    c.open = np.concatenate([open_, np.full(len(x) - len(open_), 0.6)])
    c.at_waist, c.at_neck, c.waist = at_waist, at_neck, waist
    return c, x, picture


def openness(c, x, body_):
    """How much of the sky the outside of the cloth sees, roughly: armpits and the hollow between arm and side are dark."""
    n = normals(x, triangles(c.quads))
    shut = np.zeros(len(x))
    for far, by in ((0.04, 0.5), (0.09, 0.35)):
        at, way = body_.near(x + n * far)
        shut += by * np.clip(1 - ((x + n * far - at) * way).sum(1) / far, 0, 1)
    return np.clip(1 - smooth(shut[:, None], c.quads, 2)[:, 0], 0.25, 1)


def skirt(c, ring, rows, room, hip):
    """
    Hangs a skirt from a rim: rows are heights, room how far out of the body each row is cut, hip the middle.
    The skirt's uv lies in the lower part of the picture, rows across it.
    """
    n = len(ring)
    ring = np.array(ring)
    top = c.v[ring]
    out = top[:, [0, 2]] - hip
    ways = out / np.linalg.norm(out, axis=1, keepdims=True)
    at, uv_at = len(c.v), len(c.uv)
    v, uv, metres = [], [], []
    round_ = np.linalg.norm(np.roll(top, -1, 0) - top, axis=1)
    s = np.concatenate([[0], np.cumsum(round_)])
    for r, y in enumerate(rows):
        p = hip + out + ways * room[r]
        if r > 0: v.append(np.stack([p[:, 0], np.full(n, y), p[:, 1]], 1))
        wide = np.linalg.norm(np.roll(p, -1, 0) - p, axis=1).sum()
        uv.append(np.stack([s / s[-1], np.full(n + 1, 0.40 * (1 - r / (len(rows) - 1)))], 1))
        metres.append(np.stack([s / s[-1] * wide, np.full(n + 1, y)], 1))
    c.v = np.concatenate([c.v] + v)
    c.uv = np.concatenate([c.uv] + uv)
    c.metres = np.concatenate([c.metres] + metres)
    c.w = np.concatenate([c.w] + [c.w[ring] for _ in rows[1:]])
    c.hang = np.concatenate([c.hang] + [np.full(n, min(1, (rows[0] - y) / 0.12)) for y in rows[1:]])

    def place(r, k): return np.where(r == 0, ring[k % n], at + (r - 1) * n + k % n)
    q, t, piece = [], [], []
    k = np.arange(n)
    side = (top[k, 0] + top[(k + 1) % n, 0] > 0).astype(int)
    for r in range(len(rows) - 1):
        # The rim runs the way the faces above go round it, so the ones below take it backwards.
        q.append(np.stack([place(r, k + 1), place(r, k), place(r + 1, k), place(r + 1, k + 1)], 1))
        u = uv_at + r * (n + 1)
        t.append(np.stack([u + k + 1, u + k, u + n + 1 + k, u + n + 2 + k], 1))
        piece.append(SKIRT + 2 * r + side)
    c.quads = np.concatenate([c.quads] + q)
    c.uvq = np.concatenate([c.uvq] + t)
    c.piece = np.concatenate([c.piece] + piece)


# ---------------------------------------------------------------- what falls from the head or the shoulders

def hull(p, middle, columns, heights, spread=0.11, tall=0.012):
    """How far out the outermost place is, for each way round (from straight ahead, towards their left) and each height."""
    d = p[:, [0, 2]] - middle
    r, a = np.linalg.norm(d, axis=1), np.arctan2(d[:, 0], d[:, 1])
    out = np.zeros((len(columns), len(heights)))
    tree = cKDTree(np.stack([np.cos(a) / spread, np.sin(a) / spread, p[:, 1] / tall], 1))
    ask = np.stack(np.broadcast_arrays(np.cos(columns)[:, None] / spread, np.sin(columns)[:, None] / spread, heights[None] / tall), -1).reshape(-1, 3)
    for i, near in enumerate(tree.query_ball_point(ask, 1.0)):
        if near: out.flat[i] = r[near].max()
    return out


def fall(p, middle, columns, top, low, ease, slope, wrap=True, first=0.0):
    """
    The lines cloth takes down from the crown or the neck, one for each way round: out over whatever is there, and in again no
    faster than slope lets it. Gives the heights and how far out, and how far along it is from the top.
    """
    ys = np.arange(top, low, -0.004)
    r = hull(p, middle, columns, ys) + ease
    r[:, 0] = np.maximum(first, 0)
    s = np.broadcast_to(np.asarray(slope, float).reshape(-1, 1) if np.ndim(slope) else slope, (len(columns), len(ys)))
    for i in range(1, len(ys)): r[:, i] = np.maximum(r[:, i], r[:, i - 1] - s[:, i] * 0.004)
    from scipy.ndimage import gaussian_filter1d
    r = gaussian_filter1d(r, 1.2, axis=0, mode="wrap" if wrap else "nearest")
    r[:, 3:] = gaussian_filter1d(r, 2.0, axis=1)[:, 3:]
    d = np.hypot(np.diff(r, axis=1), 0.004)
    return ys, r, np.concatenate([np.zeros((len(columns), 1)), np.cumsum(d, 1)], 1)


def grid(columns, middle, lines, marks, closed=True):
    """
    Places down the lines at the marks (columns by rows of how far along), and the quads over them. The first row may be a
    single point, the crown. uv runs round and down.
    """
    ys, r, s = lines
    n, m = marks.shape
    v = np.zeros((n, m, 3))
    for i, a in enumerate(columns):
        out, y = np.interp(marks[i], s[i], r[i]), np.interp(marks[i], s[i], ys)
        v[i] = np.stack([middle[0] + np.sin(a) * out, y, middle[1] + np.cos(a) * out], 1)
    k = n if closed else n - 1
    i, j = np.meshgrid(np.arange(k), np.arange(m - 1), indexing="ij")
    i, j = i.ravel(), j.ravel()
    at = lambda a, b: (a % n) * m + b
    # Their left is where the way round goes, and the outside of the cloth faces out.
    q = np.stack([at(i, j), at(i, j + 1), at(i + 1, j + 1), at(i + 1, j)], 1)
    cols = n + 1 if closed else n
    u = np.arange(cols) / (cols - 1)
    long = marks.max()
    uv = np.stack(np.broadcast_arrays(u[:, None], 1 - np.concatenate([marks, marks[:1]])[:cols] / long), -1).reshape(-1, 2)
    wide = 2 * np.pi * np.median(np.abs(r[:, -1])) * (1 if closed else (columns[-1] - columns[0]) / (2 * np.pi))
    metres = np.stack([uv[:, 0] * wide, (uv[:, 1] - 1) * long], 1)
    t = np.stack([i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j], 1)
    return v.reshape(-1, 3), q, uv, metres, t, i, j


def clear_of(x, quads, body_, least=0.004, rounds=6, keep=None):
    """Moves places out until the middles of the faces and of their sides, too, are clear of what is beneath."""
    e = edges(quads)
    groups = [np.arange(len(x))[:, None], e, np.asarray(quads)]
    for _ in range(rounds):
        out, count = np.zeros_like(x), np.zeros(len(x))
        for g in groups:
            p = x[g].mean(1)
            at, n = body_.near(p)
            deep = least - ((p - at) * n).sum(1)
            bad = (deep > 0) & (np.linalg.norm(p - at, axis=1) < 0.06)
            for i in range(g.shape[1]):
                np.add.at(out, g[bad, i], n[bad] * deep[bad, None]); np.add.at(count, g[bad, i], 1)
        if keep is not None: out[keep] = 0
        x = x + out / np.maximum(count, 1)[:, None]
    return x


def nearest_weights(m, p, spots, only=None, count=6):
    """The bones of the skin next to each place, blended over a few corners. spots: the skin as it lay then."""
    keep = np.arange(m.base.skin) if only is None else np.nonzero(only[: m.base.skin])[0]
    d, i = cKDTree(spots[keep]).query(p, count)
    s = 1 / (d + 0.01) ** 2
    w = (m.w[keep][i] * s[..., None]).sum(1)
    return w / w.sum(1, keepdims=True)


def over_head(m, ease=0.008, crown=7, rows=6, brow=1.655, nape=1.60, window=1.05, shut=None, low=1.30, chin=0.010, slope=0.5, spare=1.03, n=64,
              seed=1, steps=140, stiff=1.0, wave=0.0, clear=0.006, most=9.0, dag=0.0):
    """
    Whatever covers the head: coif, kerchief, veil, hood.

    brow, nape   where the part over the crown ends, before and behind; the rest hangs from there
    window       how far round to each side the face stays open, radians
    shut         after how many rows below that it closes under the chin, so far below it as chin says; None if it stays open
    low          the height of the lower edge, or one for each way round
    """
    k = m.k
    v, turned = m.turned()
    flat = m.v + m.pressed()
    skin = (v + m.pressed())[: m.base.skin]
    head = m.joint("head")
    middle = np.array([0.0, head[2] - 0.012])
    a = (np.arange(n) - n // 2) / n * 2 * np.pi
    # Under the chin it goes in to the throat at once.
    chin = m.chin - chin
    if shut is not None: slope = slope + 3.0 * np.clip(2 - 1.4 * np.abs(a) / window, 0, 1)
    lows = (low(a) if callable(low) else np.full(n, float(low))) * k
    inside = skin[(skin[:, 1] > lows.min() - 0.05) & (np.abs(skin[:, 0]) < 0.33 * k)]
    lines = fall(inside, middle, a, skin[:, 1].max() + ease, lows.min() - 0.02, ease, slope(a) if callable(slope) else slope)
    ys, r, s = lines
    to = lambda y: np.array([np.interp(-yy, -ys, s[i]) for i, yy in enumerate(np.broadcast_to(y, n))])
    turn = 0.5 - 0.5 * np.cos(a)
    ring = to((brow * (1 - turn) + nape * turn) * k)
    end = to(lows)
    marks = np.zeros((n, crown + rows + 1))
    marks[:, : crown + 1] = np.linspace(0, 1, crown + 1)[None] ** 0.9 * ring[:, None]
    for j in range(1, rows + 1):
        if shut is None: marks[:, crown + j] = ring + (end - ring) * j / rows
        elif j <= shut: marks[:, crown + j] = ring + (np.maximum(to(chin * k), ring) - ring) * j / shut
        else: marks[:, crown + j] = np.maximum(to(chin * k), ring) * (1 - (j - shut) / (rows - shut)) + end * (j - shut) / (rows - shut)
    p, q, uv, metres, t, i, j = grid(a, middle, lines, marks)
    mid = a[i] + np.pi / n
    # The face looks out of an arch, not a window: narrower at the brow, and under the chin where it closes.
    arch = np.ones(crown + rows + 1)
    arch[crown], arch[crown + 1] = .62, .86
    if shut is not None: arch[crown + shut - 1] = .70
    gone = (np.abs(mid) < window * arch[j]) & (j >= crown) & (j < crown + (rows if shut is None else shut))
    q, t, j = q[~gone], t[~gone], j[~gone]
    # The crown is one place, not one for each way round.
    crowns = np.arange(n) * (crown + rows + 1)
    q = np.where(np.isin(q, crowns), 0, q)
    used, inverse = np.unique(q, return_inverse=True)
    p, q = p[used], inverse.reshape(-1, 4)
    c = Cloth(p, q, uv, metres, t, np.zeros((len(p), len(BONES))), np.zeros(len(p)), np.zeros(len(q), int))
    rim = loops(c.quads)
    for l in rim:
        face = (p[l][:, 2] > middle[1]) & (p[l][:, 1] > lows.min() + 0.03 * k)
        for _ in range(8): p[l] = np.where(face[:, None], evened(p[l] * 0.4 + (np.roll(p[l], 1, 0) + np.roll(p[l], -1, 0)) * 0.3), p[l])
    if wave:
        d = p - [middle[0], 0, middle[1]]; d[:, 1] = 0
        d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-9)
        b = np.arctan2(d[:, 0], d[:, 2])
        rng = np.random.default_rng(seed)
        w = sum(np.sin(f * b + rng.uniform(0, 7)) for f in (7, 9, 12)) / 1.7
        p += d * (wave * w * np.clip((brow * k - p[:, 1]) / 0.25, 0, 1))[:, None]
    fine = c.finer()
    ob = Obstacle(skin, m.tri)
    sewn = np.nonzero(fine.v[:, 1] > (brow - 0.004) * k)[0]
    fine.v = clear_of(fine.v, fine.quads, ob, max(clear, 0.7 * ease))
    x = drape(fine.v, fine.quads, fine.v, ob, least=clear, most=most, steps=steps, ease=lambda p, d: np.where(p[:, 1] < brow * k - 0.02, spare, 1.0), seed=seed, grip=0.3,
              bend=2e-5 / stiff, pin=sewn)
    w = nearest_weights(m, x, skin)
    up = np.clip((x[:, 1] / k - 1.44) / 0.05, 0, 1)[:, None]
    only_head = np.zeros(len(BONES)); only_head[BONE["head"]] = 1
    w[:, [BONE["jaw"], BONE["lids"], BONE["eye.L"], BONE["eye.R"]]] = 0
    w = w / np.maximum(w.sum(1, keepdims=True), 1e-9) * (1 - up) + only_head * up
    w = smooth(w, fine.quads, 4)
    x = back(x, w, turned)
    fine.w = w
    c.w = w[: len(c.v)]
    y = clear_of(x[: len(c.v)], c.quads, Obstacle(flat[: m.base.skin], m.tri), 0.6 * clear)
    picture = bake(c, y, fine, x)
    x = y
    c.open = np.clip(openness(c, x, Obstacle(m.v[: m.base.skin], m.tri)), 0.4, 1)
    x = turned_in(c, x, rim[:2], thick=0.003, deep=0.012)
    c.open = np.concatenate([c.open, np.full(len(x) - len(c.open), 0.6)])
    return c, x, picture


def over_shoulders(m, low=1.12, opening=0.0, rows=12, n=60, ease=0.022, flare=0.10, top=1.49, seed=1, steps=200, spare=1.02, arms=True, wave=0.02, under=None, stiff=1.0,
                   collar=0.030, hangs=True):
    """
    A cape: closed all round if opening is 0, else open so many radians to each side of straight ahead, a cloak.

    arms    whether it lies on the upper arms and goes along with them; a cloak hangs behind them
    under   what is worn beneath it: places and triangles
    collar  how far off the neck it begins
    """
    k = m.k
    v, turned = m.turned()
    skin = v[: m.base.skin]
    lower = [BONE[b + s] for b in ("armturn", "forearm", "wristturn", "hand") for s in (".L", ".R")] + [i for i, b in enumerate(BONES) if b[0].startswith("finger")]
    # A cloak hangs behind the arms, whatever they do: it is not to catch on the hands.
    free = lambda w, t: t if arms else t[(w[t].sum(1)[:, lower].sum(1) < 0.35)]
    parts = [(skin, free(m.w, m.tri))]
    reach = 0.30 * k
    if under is not None:
        w0, x0, t0 = under
        t0 = free(w0, t0)
        each = np.einsum("ij,jkl->ikl", w0, turned)
        parts.append((np.einsum("ikl,il->ik", each[:, :3, :3], x0) + each[:, :3, 3], t0))
    solid = np.concatenate([p for p, _ in parts])
    neck = m.joint("neck01")
    middle = np.array([0.0, neck[2] - 0.005])
    if opening: a = np.linspace(opening, 2 * np.pi - opening, n)
    else: a = (np.arange(n) - n // 2) / n * 2 * np.pi
    face = np.concatenate([m.w[: m.base.skin, [BONE["head"], BONE["jaw"]]].sum(1) > 0.25, np.zeros(len(solid) - m.base.skin, bool)])
    if not arms:
        hang = [np.asarray(w_[:, lower].sum(1) > 0.35) for w_ in [m.w[: m.base.skin]] + ([under[0]] if under is not None else [])]
        face |= np.concatenate(hang)
    near = solid[~face & (solid[:, 1] < (top + 0.03) * k) & (solid[:, 1] > low * k - 0.1) & (np.abs(solid[:, 0]) < reach)]
    lines = fall(near, middle, a, (top + 0.02) * k, low * k - 0.02, ease, 0.0 if not arms else 0.1, wrap=not opening, first=0.0)
    ys, r, s = lines
    from scipy.ndimage import gaussian_filter1d
    rng = np.random.default_rng(seed)
    w_ = sum(rng.uniform(0.5, 1) * np.sin(f * a + rng.uniform(0, 7)) for f in (6, 8, 11, 13)) / 2
    deep = np.clip((1.36 * k - ys) / (1.36 * k - low * k), 0, 1)
    r += deep[None] * flare + (deep ** 0.6)[None] * wave * w_[:, None]
    s = np.concatenate([np.zeros((len(a), 1)), np.cumsum(np.hypot(np.diff(r, axis=1), 0.004), 1)], 1)
    lines = (ys, r, s)
    to = lambda y: np.array([np.interp(-yy, -ys, s[i]) for i, yy in enumerate(np.broadcast_to(y, n))])
    # The neck of it is so far from the neck all round, whatever the height.
    throat = gaussian_filter1d(hull(solid[~face & (solid[:, 1] > 1.44 * k) & (np.abs(solid[:, 0]) < 0.09)], middle, a, np.array([(top + 0.01) * k]), 0.3, 0.02)[:, 0], 3, mode="nearest" if opening else "wrap")
    throat = np.clip(throat, 0.05, 1.1 * np.median(throat))
    start = np.array([np.interp(throat[i] + collar, np.maximum.accumulate(r[i]), s[i]) for i in range(n)])
    start = np.minimum(start, to((1.435 + 0.025 * (1 - np.cos(a))) * k))
    end = to(low * k)
    marks = start[:, None] + (end - start)[:, None] * np.linspace(0, 1, rows + 1)[None] ** 0.95
    p, q, uv, metres, t, i, j = grid(a, middle, lines, marks, closed=not opening)
    c = Cloth(p, q, uv, metres, t, np.zeros((len(p), len(BONES))), np.zeros(len(p)), SKIRT + 2 * j + (np.sin(a[i]) > 0))
    fine = c.finer()
    tri = np.concatenate([t0 + o for (_, t0), o in zip(parts, np.cumsum([0] + [len(p) for p, _ in parts[:-1]]))])
    ob = Obstacle(solid, tri)
    fine.v = clear_of(fine.v, fine.quads, ob, 0.008)
    top_row = np.arange(n) * (rows + 1)
    sewn = np.nonzero(np.linalg.norm(fine.v[:, None] - c.v[top_row][None], axis=2).min(1) < 0.004)[0]
    if opening:
        # A cord or a clasp holds the two sides over the collarbones, and the weight behind does not pull it off.
        edge = np.concatenate([np.arange(rows + 1), (n - 1) * (rows + 1) + np.arange(rows + 1)])
        edge = edge[c.v[edge, 1] > 1.37 * k]
        sewn = np.union1d(sewn, np.nonzero(np.linalg.norm(fine.v[:, None] - fine.v[edge][None], axis=2).min(1) < 0.004)[0])
    x = drape(fine.v, fine.quads, fine.v, ob, least=0.006, steps=steps, ease=lambda p, d: np.full(len(p), spare), seed=seed, grip=0.55 if opening else 0.3, bend=2e-5 / stiff, pin=sewn)
    # Nor does it go along with an arm, down to the fingers: one that hangs near it would pull a horn out of it.
    limbs = ARMS + [i for i, b in enumerate(BONES) if b[0].startswith("finger")]
    only = None
    if not arms: only = m.w[:, limbs].sum(1) < 0.3
    w = nearest_weights(m, x, skin, only)
    if not arms: w[:, limbs] = 0; w /= w.sum(1, keepdims=True)
    w = smooth(w, fine.quads, 12)
    x = back(x, w, turned)
    fine.w, c.w = w, w[: len(c.v)]
    if under is not None: here = Obstacle(np.concatenate([m.v[: m.base.skin], under[1]]), tri)
    else: here = Obstacle(m.v[: m.base.skin], m.tri)
    y = clear_of(x[: len(c.v)], c.quads, here, 0.004)
    picture = bake(c, y, fine, x)
    x = y
    hips = m.joint("upperleg01.L")[1]
    c.hang = np.clip((hips + 0.14 - x[:, 1]) / 0.16, 0, 1) if hangs else np.zeros(len(x))
    c.open = np.clip(openness(c, x, Obstacle(m.v[: m.base.skin], m.tri)), 0.5, 1)
    if not opening:
        x = turned_in(c, x, [l for l in loops(c.quads) if c.v[l][:, 1].mean() > (top - 0.09) * k][:1])
        c.open = np.concatenate([c.open, np.full(len(x) - len(c.open), 0.6)])
    return c, x, picture


# ---------------------------------------------------------------- hats

def lathe(m, profile, band=1.655, tilt=0.0, n=40, ease=0.006, bend=None, inside=True):
    """
    A hat turned on a lathe, but to the shape of a head. profile: (how much of the head's own width, metres more, height over the band).
    bend: moves the places about afterwards, given them, the way round and the row.
    """
    k = m.k
    skin = m.v[: m.base.skin]
    head = m.joint("head")
    middle = np.array([0.0, head[2] - 0.012])
    a = (np.arange(n) - n // 2) / n * 2 * np.pi
    from scipy.ndimage import gaussian_filter1d
    r = hull(skin[skin[:, 1] > 1.6 * k], middle, a, np.array([band * k + 0.01, band * k, band * k + 0.02])).max(1) + ease
    r = gaussian_filter1d(r, 2.0, mode="wrap")
    rows = len(profile)
    f, e, h = np.array(profile, float).T
    out = r[:, None] * f + e
    v = np.stack([middle[0] + np.sin(a)[:, None] * out, np.broadcast_to(band * k + h, out.shape), middle[1] + np.cos(a)[:, None] * out], -1)
    if bend is not None: v = bend(v, a, np.arange(rows))
    if tilt:
        o = np.array([0, band * k, middle[1]])
        c_, s_ = np.cos(tilt), np.sin(tilt)
        v = (v - o) @ np.array([[1, 0, 0], [0, c_, s_], [0, -s_, c_]]) + o
    along = np.concatenate([[0], np.cumsum(np.hypot(np.diff(np.median(out, 0)), np.diff(h)))])
    i, j = (z.ravel() for z in np.meshgrid(np.arange(n), np.arange(rows - 1), indexing="ij"))
    at = lambda x, y: (x % n) * rows + y
    q = np.stack([at(i, j), at(i, j + 1), at(i + 1, j + 1), at(i + 1, j)], 1)
    uv = np.stack(np.broadcast_arrays((np.arange(n + 1) / n)[:, None], 1 - along / along[-1]), -1).reshape(-1, 2)
    metres = np.stack([uv[:, 0] * 0.62, uv[:, 1] * along[-1]], 1)
    t = np.stack([i * rows + j, i * rows + j + 1, (i + 1) * rows + j + 1, (i + 1) * rows + j], 1)
    v = v.reshape(-1, 3)
    # Where the profile begins on the axis all the first places are one.
    if f[0] == 0 and e[0] == 0: v[np.arange(n) * rows] = v[np.arange(n) * rows].mean(0)
    w = np.zeros((len(v), len(BONES))); w[:, BONE["head"]] = 1
    c = Cloth(v, q, uv, metres, t, w, np.zeros(len(v)), j)
    c.open = np.ones(len(v))
    return c, v


# ---------------------------------------------------------------- belts, aprons, shoes

def belt(c, x, waist, height=0.034, thick=0.0045, off=0.002, n=48, round_=False):
    """A band round the waist of a garment that has been let fall."""
    near = np.abs(x[:, 1] - waist) < 0.03
    near &= c.w[:, ARMS].sum(1) < 0.2
    p = x[near]
    middle = np.array([p[:, 0].mean(), p[:, 2].mean()])
    a = (np.arange(n) - n // 2) / n * 2 * np.pi
    r = hull(p, middle, a, np.array([waist]), 0.14, 0.024)[:, 0]
    from scipy.ndimage import gaussian_filter1d
    r = gaussian_filter1d(r, 1.0, mode="wrap") + off
    if round_: ring = [(thick * (1 + np.cos(b)), -thick * np.sin(b)) for b in np.linspace(np.pi, -np.pi, 8)]
    else: ring = [(-0.004, height / 2), (thick, height / 2 - 0.001), (thick + 0.001, 0), (thick, -height / 2 + 0.001), (-0.004, -height / 2)]
    rows = len(ring)
    v = np.array([[middle[0] + np.sin(b) * (r[i] + e), waist + h, middle[1] + np.cos(b) * (r[i] + e)] for i, b in enumerate(a) for e, h in ring])
    i, j = (z.ravel() for z in np.meshgrid(np.arange(n), np.arange(rows - 1), indexing="ij"))
    at = lambda p_, y: (p_ % n) * rows + y
    q = np.stack([at(i, j), at(i, j + 1), at(i + 1, j + 1), at(i + 1, j)], 1)
    uv = np.stack(np.broadcast_arrays((np.arange(n + 1) / n)[:, None], 1 - np.arange(rows) / (rows - 1)), -1).reshape(-1, 2)
    metres = np.stack([uv[:, 0] * 0.95, uv[:, 1] * height], 1)
    t = np.stack([i * rows + j, i * rows + j + 1, (i + 1) * rows + j + 1, (i + 1) * rows + j], 1)
    d, near_ = cKDTree(x).query(v, 4)
    s = 1 / (d + 0.004)
    w = (c.w[near_] * s[..., None]).sum(1)
    out = Cloth(v, q, uv, metres, t, w / w.sum(1, keepdims=True), np.zeros(len(v)))
    out.open = np.full(len(v), 0.95)
    return out, v


def hung_strip(c, x, at, long, wide, thick=0.004, hang=True, rows=8):
    """A strip that hangs down over a skirt from a place at the waist: the end of a belt, a cord."""
    f = front(x, c.quads)
    ys = at[1] - np.linspace(0, long, rows)
    p = []
    for y in ys:
        for dx, dz in ((-wide / 2, 0), (-wide / 2, thick), (wide / 2, thick), (wide / 2, 0)):
            p.append([at[0] + dx, y, f(at[0] + dx * 0.5, y) + 0.002 + dz])
    p = np.array(p)
    p = p.reshape(rows, 4, 3); p[:, :, 2] = np.maximum.accumulate(p[:, :, 2] - 0.0, 0) * 0.5 + p[:, :, 2] * 0.5
    i, j = (z.ravel() for z in np.meshgrid(np.arange(rows - 1), np.arange(3), indexing="ij"))
    q = np.stack([i * 4 + j, (i + 1) * 4 + j, (i + 1) * 4 + j + 1, i * 4 + j + 1], 1)
    v = p.reshape(-1, 3)
    uv = np.stack([np.tile(np.arange(4) / 3, rows), np.repeat(1 - np.arange(rows) / (rows - 1), 4)], 1)
    d, near_ = cKDTree(x).query(v, 4)
    s = 1 / (d + 0.004); s /= s.sum(1, keepdims=True)
    out = Cloth(v, q, uv, uv * [wide, long], q, (c.w[near_] * s[..., None]).sum(1), (c.hang[near_] * s).sum(1) if hang else np.zeros(len(v)))
    out.open = np.ones(len(v))
    return out, v


def ribbon(c, x, path, out, width, closed=False, thick=0.003):
    """A flat strip along a path over a garment; out: which way is away from the body at every place of it."""
    n = len(path)
    ahead = np.roll(path, -1, 0) - np.roll(path, 1, 0) if closed else np.gradient(path, axis=0)
    across_ = np.cross(ahead, out)
    across_ /= np.maximum(np.linalg.norm(across_, axis=1, keepdims=True), 1e-9)
    rows = [(-0.5, -0.4), (-0.46, 1), (0.46, 1), (0.5, -0.4)]
    v = np.stack([path + across_ * s * width + out * thick * o for s, o in rows], 1).reshape(-1, 3)
    m = n if closed else n - 1
    i, j = (z.ravel() for z in np.meshgrid(np.arange(m), np.arange(3), indexing="ij"))
    q = np.stack([(i % n) * 4 + j, (i + 1) % n * 4 + j, (i + 1) % n * 4 + j + 1, (i % n) * 4 + j + 1], 1)
    t = np.stack([i * 4 + j, (i + 1) * 4 + j, (i + 1) * 4 + j + 1, i * 4 + j + 1], 1)
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(np.concatenate([path, path[:1]]) if closed else path, axis=0), axis=1))])
    uv = np.stack([np.tile(np.arange(4) / 3, len(long)), np.repeat(1 - long / long[-1], 4)], 1)
    d, near_ = cKDTree(x).query(v, 4)
    s = 1 / (d + 0.004); s /= s.sum(1, keepdims=True)
    r = Cloth(v, q, uv, uv * [width, long[-1]], t, (c.w[near_] * s[..., None]).sum(1), (c.hang[near_] * s).sum(1))
    r.open = np.full(len(v), 0.95)
    # Seen from without it has to be wound the same way as everything else.
    a = v[q[:, 0]]
    if (np.cross(v[q[:, 1]] - a, v[q[:, 3]] - a) * out[(q[:, 0] // 4)]).sum() < 0: r.quads, r.uvq = r.quads[:, ::-1].copy(), r.uvq[:, ::-1].copy()
    return r, v


def strap(m, c, x, high=(-0.105, 1.45), low=(0.175, 1.0), width=0.036, off=0.004, n=56):
    """From one shoulder to the other hip and back up behind: pulled tight, so it goes straight from bump to bump."""
    from scipy.spatial import ConvexHull
    a, b = np.array([*high, 0]) * m.k, np.array([*low, 0]) * m.k
    along = (b - a) / np.linalg.norm(b - a)
    side = np.cross(along, [0, 0, 1.0])
    free = c.w[:, ARMS].sum(1) < 0.35
    e = edges(c.quads)
    e = e[free[e].all(1)]
    d = (x - a) @ side
    e = e[(d[e[:, 0]] < 0) != (d[e[:, 1]] < 0)]
    t = d[e[:, 0]] / (d[e[:, 0]] - d[e[:, 1]])
    p = x[e[:, 0]] + (x[e[:, 1]] - x[e[:, 0]]) * t[:, None]
    f = np.stack([(p - a) @ along, p[:, 2]], 1)
    f = f[f[:, 0] < np.linalg.norm(b - a) + 0.03]
    f = f[ConvexHull(f).vertices]
    ring = np.concatenate([f, f[:1]])
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))])
    s = np.arange(n) / n * long[-1]
    f = np.stack([np.interp(s, long, ring[:, k]) for k in (0, 1)], 1)
    for _ in range(2): f = f * 0.5 + (np.roll(f, 1, 0) + np.roll(f, -1, 0)) * 0.25
    way = np.roll(f, -1, 0) - np.roll(f, 1, 0)
    o = np.stack([way[:, 1], -way[:, 0]], 1)
    o /= np.linalg.norm(o, axis=1, keepdims=True)
    o *= np.sign((o * (f - f.mean(0))).sum())
    f = f + o * off
    return ribbon(c, x, a + f[:, :1] * along + f[:, 1:] * [0, 0, 1.0], o[:, :1] * along + o[:, 1:] * [0, 0, 1.0], width, True)


def laid(c, x, guess, width, off=0.004, n=40, thick=0.003, hangs=None):
    """A strip laid over a garment from place to place: guess says about where. Below hangs it does not follow every fold."""
    guess = np.array(guess, float)
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(guess, axis=0), axis=1))])
    s = np.linspace(0, long[-1], n)
    p = np.stack([np.interp(s, long, guess[:, k]) for k in range(3)], 1)
    normal = normals(x, triangles(c.quads))
    near = cKDTree(x)
    for turn in range(4):
        d, i = near.query(p, 5)
        w = 1 / (d + 0.01); w /= w.sum(1, keepdims=True)
        at, o = (x[i] * w[..., None]).sum(1), (normal[i] * w[..., None]).sum(1)
        o /= np.linalg.norm(o, axis=1, keepdims=True)
        p = p + o * ((at - p) * o).sum(1, keepdims=True)
        if turn < 3: p[1:-1] = p[1:-1] * 0.4 + (p[2:] + p[:-2]) * 0.3
    for _ in range(3): o[1:-1] = o[1:-1] * 0.4 + (o[2:] + o[:-2]) * 0.3
    o /= np.linalg.norm(o, axis=1, keepdims=True)
    p = p + o * off
    if hangs is not None:
        from scipy.ndimage import gaussian_filter1d, maximum_filter1d
        free = np.clip((hangs - p[:, 1]) / 0.08, 0, 1)[:, None]
        z = gaussian_filter1d(maximum_filter1d(p[:, 2], 7), 5) + 0.006
        p = p * (1 - free) + np.stack([guess[0, 0] * np.sign(p[:, 0]) * np.sign(guess[0, 0]), p[:, 1], z], 1) * free
        o = o * (1 - free) + np.array([0, 0.1, 1.0]) * free
        o /= np.linalg.norm(o, axis=1, keepdims=True)
    return ribbon(c, x, p, o, width, False, thick)


def front(x, quads, size=420):
    """How far forward a garment reaches at (x, y), from a picture of it taken from in front."""
    from scipy.ndimage import gaussian_filter, grey_closing, maximum_filter
    lo, hi = np.array([-0.45, 0.0]), np.array([0.45, 1.8])
    k = size / (hi[0] - lo[0])
    w, h = size, int((hi[1] - lo[1]) * k)
    tri = triangles(quads)
    which, bary = raster((x[:, :2] - lo) * k, -x[:, 2], tri, w, h)
    z = np.where(which >= 0, across(x[:, 2:], tri, which, bary)[..., 0], -1)
    z = maximum_filter(z, 9)
    z = np.where(z > -1, z, -0.3)
    z = gaussian_filter(z, 4)

    def at(px, py):
        i = np.clip(((np.asarray(px) - lo[0]) * k).astype(int) if np.ndim(px) else int((px - lo[0]) * k), 0, w - 1)
        j = np.clip(((np.asarray(py) - lo[1]) * k).astype(int) if np.ndim(py) else int((py - lo[1]) * k), 0, h - 1)
        return z[j, i]
    return at


def apron(m, c, x, top=1.27, low=0.42, half=(0.115, 0.135, 0.215), columns=14, seed=3):
    """A cloth tied on in front: up to the breast (its upper rows can be left off) and down to the shins."""
    k = m.k
    waist = c.waist - 0.012
    ys = np.concatenate([np.linspace(top * k, waist, 6)[:-1], np.linspace(waist, low * k, 12)])
    f = front(x, c.quads)
    p, pieces = [], []
    for y in ys:
        up = y > waist + 1e-6
        h = np.interp(-y, [-top * k, -waist, -low * k], half) * k
        px = np.linspace(-h, h, columns)
        z = f(px, np.full(columns, y)) + 0.010
        z = np.maximum(z, z.max() - 0.10 * k)
        if not up: z += 0.006 * np.sin(np.linspace(0, 9 * np.pi, columns)) * min(1, (waist - y) / 0.1) + 0.008
        p.append(np.stack([px, np.full(columns, y), z], 1))
    v = np.concatenate(p)
    n, r = columns, len(ys)
    i, j = (z.ravel() for z in np.meshgrid(np.arange(r - 1), np.arange(n - 1), indexing="ij"))
    q = np.stack([i * n + j, (i + 1) * n + j, (i + 1) * n + j + 1, i * n + j + 1], 1)
    uv = np.stack([np.tile(np.arange(n) / (n - 1), r), np.repeat((ys - ys[-1]) / (ys[0] - ys[-1]), n)], 1)
    metres = np.stack([v[:, 0], v[:, 1]], 1)
    c2 = Cloth(v, q, uv, metres, q, np.zeros((len(v), len(BONES))), np.zeros(len(v)), np.where(i < 5, 1, 0))
    fine = c2.finer()
    ob = Obstacle(x, triangles(c.quads))
    tied = np.nonzero((np.abs(fine.v[:, 1] - waist) < 0.004) | (fine.v[:, 1] > top * k - 0.002))[0]
    y = drape(fine.v, fine.quads, fine.v, ob, least=0.006, steps=140, ease=lambda p, d: np.full(len(p), 1.03), seed=seed, grip=0.3, bend=8e-6, pin=tied)
    d, near_ = cKDTree(x).query(y, 5)
    s = 1 / (d + 0.004); s /= s.sum(1, keepdims=True)
    fine.w = (c.w[near_] * s[..., None]).sum(1)
    hang = (c.hang[near_] * s).sum(1)
    picture = bake(c2, y[: len(v)], fine, y)
    c2.w, c2.hang = fine.w[: len(v)], hang[: len(v)]
    c2.open = np.ones(len(v))
    return c2, y[: len(v)], picture


def suit(m, low, high, off, rounds=0, ease=None, steps=0, sole=False, seed=2):
    """Hose, shoes and boots, from the body suit that lies over MakeHuman's legs and feet: from one height to another."""
    k = m.k
    f = m.base.faces["helper-tights"]
    v = m.v
    y = v[f[:, :, 0]].mean(1)[:, 1]
    keep = (y > low * k) & (y < high * k) & (np.abs(v[f[:, :, 0]].mean(1)[:, 0]) < 0.30 * k)
    places, inverse = np.unique(f[keep][:, :, 0], return_inverse=True)
    q = inverse.reshape(-1, 4)
    p = v[places].copy()
    rim = [l for l in loops(q) if len(l) > 6]
    for l in rim:
        at = p[l].mean(0); at[1] = (high if at[1] > (low + high) / 2 * k else low) * k
        p[l] = neat(p[l], (at, np.array([0, 1.0, 0])), 5)
    held = np.zeros(len(p))
    for l in rim: held[l] = 1
    if sole: held = np.maximum(held, np.clip((p[:, 1] / k - 0.10) / 0.04, 0, 1))
    p = smooth(p, q, rounds, keep=held) if rounds else p
    n = normals(p, triangles(q))
    p = p + n * off
    if sole:
        # A foot stands on leather, and that has an edge.
        flat = np.clip((0.022 - p[:, 1]) / 0.012, 0, 1)
        out = n * [1, 0, 1]
        p = p + out * (0.004 * flat * (p[:, 1] > 0.004))[:, None]
        p[:, 1] = np.where(p[:, 1] < 0.012, 0.0, p[:, 1])
    side = np.sign(p[:, 0])
    legs = np.abs(p[:, 0]) - np.interp(p[:, 1] / k, [0, 0.45, 0.9], [0.20, 0.13, 0.10]) * k
    a = np.arctan2(legs, p[:, 2] - np.interp(p[:, 1] / k, [0, 0.1, 0.9], [0.05, -0.02, 0.0]))
    uv = np.stack([(a / (2 * np.pi) + 0.5) * 0.48 + np.where(side > 0, 0.5, 0.01), np.clip(p[:, 1] / (high * k), 0, 1)], 1)
    # The way round comes back to where it began on the inside of the leg: the faces there get corners of their own.
    t = q.copy()
    extra, uvs = {}, [uv]
    for fi, qs in enumerate(q):
        u = uv[qs, 0]
        if u.max() - u.min() > 0.24:
            for c_ in range(4):
                if u[c_] < u.max() - 0.24:
                    key = qs[c_]
                    if key not in extra:
                        extra[key] = len(uv) + len(extra); uvs.append(uv[key:key + 1] + [0.48, 0])
                    t[fi, c_] = extra[key]
    uv = np.concatenate(uvs)
    metres = np.stack([uv[:, 0] * 0.75, uv[:, 1] * high * k], 1)
    c = Cloth(p, q, uv, metres, t, m.w[places], np.zeros(len(p)), np.minimum((p[q].mean(1)[:, 1] / k * 20).astype(int), 30))
    picture = None
    x = p
    if steps:
        fine = c.finer()
        inner = Obstacle(v[: m.base.skin], m.tri)
        fast = np.nonzero(np.linalg.norm(fine.v[:, None] - np.concatenate([p[l] for l in rim])[None], axis=2).min(1) < 0.003)[0]
        x = drape(fine.v, fine.quads, fine.v, inner, least=np.minimum(off, 0.004), most=0.03, steps=steps, ease=ease, seed=seed, grip=0.5, bend=1e-5, pin=np.unique(np.concatenate([fast, np.nonzero(fine.v[:, 1] < 0.045 * k)[0]])) if sole else fast)
        picture = bake(c, x[: len(p)], fine, x)
        x = x[: len(p)]
    c.open = np.clip(openness(c, x, Obstacle(v[: m.base.skin], m.tri)), 0.5, 1)
    top = [l for l in rim if x[l][:, 1].mean() > (low + high) / 2 * k]
    if sole:
        x = turned_in(c, x, top)
        c.open = np.concatenate([c.open, np.full(len(x) - len(c.open), 0.6)])
    return c, x, picture


# ---------------------------------------------------------------- pictures of folds

def bake(low, low_v, high, high_v, size=512):
    """
    What the fine cloth does between the corners of the coarse one, as a picture on the coarse one's uv:
    red and green the normal's x and y as the shader will turn them back, blue how open the fold is.
    """
    t3, tuv = triangles(low.quads), triangles(low.uvq, low.quads)
    h3, huv = triangles(high.quads), triangles(high.uvq, high.quads)

    def spread(uv): return np.stack([uv[:, 0] * size, (1 - uv[:, 1]) * size], 1)

    which, bary = raster(spread(high.uv), np.zeros(len(high.uv)), huv, size, size)
    fine = across(normals(high_v, h3), h3, which, bary)
    # How deep in a fold: where the cloth is hollow, measured against itself smoothed.
    hollow = ((smooth(high_v, high.quads, 12) - high_v) * normals(high_v, h3)).sum(1)
    hollow = across(hollow[:, None], h3, which, bary)[..., 0]
    seen = which >= 0
    which, bary = raster(spread(low.uv), np.zeros(len(low.uv)), tuv, size, size)
    n = across(normals(low_v, t3), t3, which, bary)
    n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
    # The tangent as the shader finds it: which way u grows over this triangle.
    e1, e2 = low_v[t3[:, 1]] - low_v[t3[:, 0]], low_v[t3[:, 2]] - low_v[t3[:, 0]]
    d1, d2 = low.uv[tuv[:, 1]] - low.uv[tuv[:, 0]], low.uv[tuv[:, 2]] - low.uv[tuv[:, 0]]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)
    tangent = ((e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det[:, None])[np.maximum(which, 0)]
    tangent -= n * (tangent * n).sum(-1, keepdims=True)
    tangent /= np.maximum(np.linalg.norm(tangent, axis=-1, keepdims=True), 1e-9)
    other = np.cross(n, tangent) * np.sign(det)[np.maximum(which, 0)][..., None]
    fine /= np.maximum(np.linalg.norm(fine, axis=-1, keepdims=True), 1e-9)
    x, y = np.clip((fine * tangent).sum(-1), -0.85, 0.85), np.clip((fine * other).sum(-1), -0.85, 0.85)
    open_ = np.clip(1 - hollow * 55, 0.35, 1.25) / 1.25
    return bleed(np.stack([x * 0.5 + 0.5, y * 0.5 + 0.5, open_], -1), seen & (which >= 0), (0.5, 0.5, 0.8))


def bleed(image, good, blank):
    """Carries what is there out over the bare parts, so that the smaller copies of the picture do not mix emptiness in."""
    from scipy.ndimage import distance_transform_edt
    if not good.any(): return np.broadcast_to(np.array(blank), image.shape).copy()
    d, at = distance_transform_edt(~good, return_indices=True)
    out = image[at[0], at[1]]
    out[d > 24] = blank
    return out


# ---------------------------------------------------------------- from one body to another

def carry(x, quads, m, to, clear=0.005, piece=None):
    """Moves what was made for one body onto another: along with the skin next to it, smoothly, and then out of it where it must."""
    s = m.base.skin
    d, i = cKDTree(m.v[:s]).query(x, 40)
    near = 1 / (d ** 2 + (0.02 + 0.6 * d[:, :1]) ** 2 * 0.3)
    move = ((to.v[:s] - m.v[:s])[i] * near[..., None]).sum(1) / near.sum(1, keepdims=True)
    move = smooth(move, quads, 6)
    y = x + move
    ob = Obstacle(to.v[:s], to.tri)
    for _ in range(3):
        at, n = ob.near(y)
        deep = ((y - at) * n).sum(1)
        push = np.where((deep < clear) & (np.linalg.norm(y - at, axis=1) < 0.08), clear - deep, 0)
        y = y + n * smooth(push[:, None], quads, 1)
    return y if piece is None else inside(y, quads, piece)


def fitted_to(m, x):
    """For what sits on a head: the three corners of the skin each place goes with, their shares, and how far off it stands."""
    tri = m.tri
    a, b, c = (m.v[tri[:, i]] for i in range(3))
    centre = (a + b + c) / 3
    _, near = cKDTree(centre).query(x, 12)
    best = np.full(len(x), 1e9); ids = np.zeros((len(x), 3), int); share = np.zeros((len(x), 3))
    for col in range(near.shape[1]):
        f = near[:, col]
        A, B, C = a[f], b[f], c[f]
        e0, e1, e2 = B - A, C - A, x - A
        d00, d01, d11, d20, d21 = (e0 * e0).sum(1), (e0 * e1).sum(1), (e1 * e1).sum(1), (e2 * e0).sum(1), (e2 * e1).sum(1)
        den = np.maximum(d00 * d11 - d01 * d01, 1e-14)
        v_ = np.clip((d11 * d20 - d01 * d21) / den, 0, 1)
        w_ = np.clip((d00 * d21 - d01 * d20) / den, 0, 1)
        over = np.maximum(v_ + w_, 1)
        v_, w_ = v_ / over, w_ / over
        s = np.stack([1 - v_ - w_, v_, w_], 1)
        d = np.linalg.norm(x - (A * s[:, :1] + B * s[:, 1:2] + C * s[:, 2:]), axis=1)
        closer = d < best
        best[closer], ids[closer], share[closer] = d[closer], tri[f][closer], s[closer]
    return ids, share, x - (m.v[ids] * share[..., None]).sum(1)
