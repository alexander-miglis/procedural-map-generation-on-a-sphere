"""What prep-people.py needs of geometry: a cloth simulation, a rasteriser for baking and for looking, and mesh odds and ends."""

import numpy as np
from numba import njit
from scipy.spatial import cKDTree

# ---------------------------------------------------------------- meshes


def triangles(quads, by=None):
    """Quads as triangles; those that were triangles all along (last corner twice, in by if given) stay one."""
    q = np.asarray(quads)
    a, b, m = q[:, [0, 1, 2]], q[:, [0, 2, 3]], q if by is None else np.asarray(by)
    b = b[(m[:, 2] != m[:, 3]) & (m[:, 0] != m[:, 3])]
    return np.concatenate([a, b])


def normals(v, tri):
    n = np.zeros_like(v)
    c = np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]])
    for k in range(3): np.add.at(n, tri[:, k], c)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def edges(quads):
    """Every edge once."""
    q = np.asarray(quads)
    e = np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 3]], q[:, [3, 0]]])
    e = e[e[:, 0] != e[:, 1]]
    return np.unique(np.sort(e, 1), axis=0)


def smooth(v, quads, rounds, by=0.5, keep=None):
    """Moves each corner toward the middle of its neighbours."""
    e = edges(quads)
    count = np.bincount(e.ravel(), minlength=len(v)).astype(float)
    v = v.copy()
    for _ in range(rounds):
        s = np.zeros_like(v)
        np.add.at(s, e[:, 0], v[e[:, 1]])
        np.add.at(s, e[:, 1], v[e[:, 0]])
        m = np.where(count[:, None] > 0, s / np.maximum(count, 1)[:, None], v)
        step = (m - v) * by
        if keep is not None: step *= (1 - keep)[:, None]
        v += step
    return v


def loops(quads):
    """The open rims of a mesh, each a ring of corners in the order the faces go round it."""
    q = np.asarray(quads)
    d = np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 3]], q[:, [3, 0]]])
    d = d[d[:, 0] != d[:, 1]]
    have = {(a, b) for a, b in d.tolist()}
    after = {a: b for a, b in have if (b, a) not in have}
    out = []
    while after:
        start, at = next(iter(after.items()))
        ring = [start]
        del after[start]
        while at != start and at in after:
            ring.append(at)
            at = after.pop(at)
        out.append(ring)
    return sorted(out, key=len, reverse=True)


def subdivide(count, quads):
    """
    Each quad in four. Gives the new faces and, for every new corner, the four old ones it is the mean of,
    so that anything known at the corners can be carried over.
    """
    q = np.asarray(quads)
    pairs = np.concatenate([q[:, [0, 1]], q[:, [1, 2]], q[:, [2, 3]], q[:, [3, 0]]])
    e, inverse = np.unique(np.sort(pairs, 1), axis=0, return_inverse=True)
    m = len(q)
    mid = count + inverse.reshape(4, m).T
    centre = count + len(e) + np.arange(m)
    new = np.concatenate([np.stack([q[:, k], mid[:, k], centre, mid[:, (k + 3) % 4]], 1) for k in range(4)])
    from_ = np.concatenate([np.repeat(np.arange(count)[:, None], 4, 1), e[:, [0, 1, 0, 1]], q])
    return new, from_


# ---------------------------------------------------------------- cloth


class Obstacle:
    """A body that cloth lies on: asked for the nearest bit of its surface."""

    def __init__(self, v, tri):
        a, b, c = v[tri[:, 0]], v[tri[:, 1]], v[tri[:, 2]]
        n = normals(v, tri)
        used = np.unique(tri)
        spots, ways = [v[used]], [n[used]]
        for u, w in ((1 / 3, 1 / 3), (0.6, 0.2), (0.2, 0.6), (0.2, 0.2)):
            spots.append(a + (b - a) * u + (c - a) * w)
            m = n[tri[:, 0]] * (1 - u - w) + n[tri[:, 1]] * u + n[tri[:, 2]] * w
            ways.append(m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9))
        self.p, self.n = np.concatenate(spots), np.concatenate(ways)
        self.tree = cKDTree(self.p)

    def near(self, x):
        _, i = self.tree.query(x, workers=2)
        return self.p[i], self.n[i]


@njit(cache=True, fastmath=True)
def _relax(x, old, inv, ei, ej, rest, give, way, order, at, face, least, most, grip, rounds, h2):
    m = len(ei)
    for _ in range(rounds):
        for kk in range(m):
            k = order[kk]
            i, j = ei[k], ej[k]
            wi, wj = inv[i], inv[j]
            w = wi + wj
            if w == 0: continue
            dx, dy, dz = x[i, 0] - x[j, 0], x[i, 1] - x[j, 1], x[i, 2] - x[j, 2]
            l = (dx * dx + dy * dy + dz * dz) ** 0.5 + 1e-9
            c = l - rest[k]
            if way[k] > 0 and c > 0: continue          # these only keep apart
            if way[k] < 0 and c < 0: continue          # and these only hold together
            s = c / (l * (w + give[k] / h2)) * 0.9
            x[i, 0] -= wi * s * dx; x[i, 1] -= wi * s * dy; x[i, 2] -= wi * s * dz
            x[j, 0] += wj * s * dx; x[j, 1] += wj * s * dy; x[j, 2] += wj * s * dz
        for i in range(len(x)):
            if inv[i] == 0: continue
            d = (x[i, 0] - at[i, 0]) * face[i, 0] + (x[i, 1] - at[i, 1]) * face[i, 1] + (x[i, 2] - at[i, 2]) * face[i, 2]
            push = 0.0
            if d < least[i]: push = least[i] - d
            elif d > most[i]: push = most[i] - d
            if push != 0.0:
                for a in range(3): x[i, a] += push * face[i, a]
                # What touches drags.
                for a in range(3): x[i, a] -= (x[i, a] - old[i, a]) * grip[i]


def drape(x, faces, rest_at, body, least=0.004, most=9.0, steps=160, rounds=4, parts=4, ease=None, stiff=2e-7, bend=2e-5, pin=None,
          grip=0.25, dt=0.012, gravity=9.8, still=0.985, wind=None, more=None, seed=1, floor=0.004):
    """
    Lets cloth fall.

    x           where it starts
    rest_at     the shape it was cut to: lengths are taken from there
    ease        how much more cloth there is than that, given the middles and the directions of the threads
    least/most  how close to and how far from the body each corner has to stay
    parts       every step is taken in so many small ones: cloth that is not to stretch wants short steps more than many rounds
    more        further ties, (pairs, lengths, how much they give, 1 if they only push and -1 if they only pull)
    """
    q = np.asarray(faces)
    ease = ease or (lambda middle, way: np.ones(len(middle)))

    def lengths(p):
        d = rest_at[p[:, 0]] - rest_at[p[:, 1]]
        l = np.linalg.norm(d, axis=1)
        return l * ease((rest_at[p[:, 0]] + rest_at[p[:, 1]]) / 2, d / np.maximum(l, 1e-9)[:, None])

    e = edges(q)
    c = np.unique(np.sort(np.concatenate([q[:, [0, 2]], q[:, [1, 3]]]), 1), axis=0)
    rows = [(e, lengths(e), np.full(len(e), stiff), np.zeros(len(e))), (c, lengths(c), np.full(len(c), stiff * 30), np.zeros(len(c)))]
    # Bending: a corner and the one after the next along the weave. They only keep each other from folding shut.
    beside = [[] for _ in range(len(x))]
    for i, j in e.tolist(): beside[i].append(j); beside[j].append(i)
    face_of = [set() for _ in range(len(x))]
    for k, f in enumerate(q.tolist()):
        for i in f: face_of[i].add(k)
    far = []
    for i, near in enumerate(beside):
        if len(near) != 4: continue
        for m in range(4):
            for n in range(m + 1, 4):
                if not (face_of[near[m]] & face_of[near[n]]): far.append((near[m], near[n], i))
    far = np.array(far)
    l = lengths(far[:, [0, 2]]) + lengths(far[:, [1, 2]])
    rows.append((far[:, :2], l * 0.985, np.full(len(far), bend), np.ones(len(far))))
    if more is not None: rows.append(more)
    ij = np.concatenate([r[0] for r in rows]).astype(np.int64)
    rest, give, way = (np.concatenate([r[k] for r in rows]).astype(float) for k in (1, 2, 3))
    rng = np.random.default_rng(seed)
    order = rng.permutation(len(ij)).astype(np.int64)
    inv = np.ones(len(x))
    if pin is not None: inv[pin] = 0
    least, most, grip = (np.broadcast_to(np.asarray(z, float), len(x)).copy() for z in (least, most, grip))
    x, v = x.astype(float).copy(), np.zeros_like(x, dtype=float)
    pull = np.array([0, -gravity, 0.0])
    dt, still = dt / parts, still ** (1 / parts)
    for step in range(steps):
        if step % 3 == 0 or step < 6: at, face = body.near(x)
        for _ in range(parts):
            old = x.copy()
            v += pull * dt
            if wind is not None: v += wind * dt
            v[inv == 0] = 0
            x += v * dt
            _relax(x, old, inv, ij[:, 0], ij[:, 1], rest, give, way, order, at, face, least, most, grip, rounds, dt * dt)
            x[:, 1] = np.maximum(x[:, 1], floor)
            v = (x - old) / dt * still
            speed = np.linalg.norm(v, axis=1, keepdims=True)
            v *= np.minimum(1, 1.5 / np.maximum(speed, 1e-9))
    return x


# ---------------------------------------------------------------- pictures


@njit(cache=True, fastmath=True)
def _fill(xy, z, tri, depth, which, bary):
    h, w = depth.shape
    for t in range(len(tri)):
        a, b, c = tri[t, 0], tri[t, 1], tri[t, 2]
        x0, y0, x1, y1, x2, y2 = xy[a, 0], xy[a, 1], xy[b, 0], xy[b, 1], xy[c, 0], xy[c, 1]
        area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(area) < 1e-12: continue
        lo_x, hi_x = max(0, int(np.floor(min(x0, x1, x2) - 0.5))), min(w - 1, int(np.ceil(max(x0, x1, x2) - 0.5)))
        lo_y, hi_y = max(0, int(np.floor(min(y0, y1, y2) - 0.5))), min(h - 1, int(np.ceil(max(y0, y1, y2) - 0.5)))
        for py in range(lo_y, hi_y + 1):
            for px in range(lo_x, hi_x + 1):
                sx, sy = px + 0.5, py + 0.5
                u = ((sx - x0) * (y2 - y0) - (x2 - x0) * (sy - y0)) / area
                v = ((x1 - x0) * (sy - y0) - (sx - x0) * (y1 - y0)) / area
                if u < -1e-6 or v < -1e-6 or u + v > 1 + 1e-6: continue
                d = z[a] * (1 - u - v) + z[b] * u + z[c] * v
                if d < depth[py, px]:
                    depth[py, px] = d
                    which[py, px] = t
                    bary[py, px, 0], bary[py, px, 1] = u, v


def raster(xy, z, tri, w, h):
    """Which triangle is seen at each pixel, or -1, and where on it."""
    depth, which, bary = np.full((h, w), 1e30), np.full((h, w), -1, np.int64), np.zeros((h, w, 2))
    _fill(np.asarray(xy, float), np.asarray(z, float), np.asarray(tri, np.int64), depth, which, bary)
    return which, bary


def across(values, tri, which, bary):
    """Whatever is known at the corners, at each pixel."""
    t = tri[np.maximum(which, 0)]
    u, v = bary[..., :1], bary[..., 1:]
    return values[t[..., 0]] * (1 - u - v) + values[t[..., 1]] * u + values[t[..., 2]] * v


def look(meshes, turn=0.0, size=(500, 900), middle=(0, 0.88, 0), tall=1.9, sun=(0.4, 0.6, 0.7), pitch=0.0):
    """A quick picture of [(corners, triangles, colour or colours)], seen from straight ahead after a turn."""
    w, h = size
    c, s, cp, sp = np.cos(turn), np.sin(turn), np.cos(pitch), np.sin(pitch)
    r = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]]) @ np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    v, t, n, col, at = [], [], [], [], 0
    for p, tri, paint in meshes:
        v.append((p - np.array(middle)) @ r.T)
        n.append(normals(p, tri) @ r.T)
        t.append(tri + at)
        col.append(np.broadcast_to(np.asarray(paint, float), p.shape))
        at += len(p)
    v, t, n, col = (np.concatenate(z) for z in (v, t, n, col))
    k = h / tall
    which, bary = raster(np.stack([w / 2 + v[:, 0] * k, h / 2 - v[:, 1] * k], 1), -v[:, 2], t, w, h)
    m = across(n, t, which, bary)
    m /= np.maximum(np.linalg.norm(m, axis=-1, keepdims=True), 1e-9)
    l = np.array(sun) / np.linalg.norm(sun)
    front = np.where(m[..., 2:] < 0, -1, 1)
    shade = 0.28 + 0.12 * m[..., 1:2] * front + 0.65 * np.maximum((m * front) @ l, 0)[..., None]
    out = across(col, t, which, bary) * shade
    out[which < 0] = (0.55, 0.62, 0.68)
    return (np.clip(out, 0, 1) * 255).astype(np.uint8)
