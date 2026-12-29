"""One closed skin around many loose parts: gaps between panels, grille bars and lamp insides are bridged, large openings stay."""
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree
from skimage.measure import marching_cubes


def spots(V, T, step):
    """Points spread over the triangles, at most `step` apart."""
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    long = np.maximum.reduce([np.linalg.norm(b - a, axis=1), np.linalg.norm(c - b, axis=1), np.linalg.norm(a - c, axis=1)])
    n = np.clip(np.ceil(long / step).astype(int), 1, 400)
    out = [V[np.unique(T)]]
    for k in np.unique(n):
        i = n == k
        g = np.array([(x, y) for x in range(k + 1) for y in range(k + 1 - x)], float) / k
        for q in np.array_split(np.flatnonzero(i), max(1, i.sum() * len(g) // 2000000)):
            p = a[q][:, None] + (b - a)[q][:, None] * g[None, :, :1] + (c - a)[q][:, None] * g[None, :, 1:]
            out.append(p.reshape(-1, 3))
    P = np.concatenate(out)
    key = np.floor(P / (step * .7)).astype(np.int64)
    key = (key[:, 0] + 5000) * 10007 * 10007 + (key[:, 1] + 5000) * 10007 + key[:, 2] + 5000
    return P[np.unique(key, return_index=True)[1]]


def backed(V, N, T, deep=.02, step=.006):
    """Points behind single sheets, so that a panel with air on both sides still counts as solid. Never past the far side of a thin bar."""
    from trim import Rays, face
    fn, _ = face(V, T)
    fn = np.where(((N[T].mean(1) * fn).sum(1) < 0)[:, None], -fn, fn)
    out = []
    long = np.linalg.norm(np.ptp(V[T], axis=1), axis=1)
    n = np.clip(np.ceil(long / step).astype(int), 1, 300)
    R = Rays(V, T)
    for k in np.unique(n):
        i = np.flatnonzero(n == k)
        g = np.array([(x, y) for x in range(k + 1) for y in range(k + 1 - x)], float) / k * .98 + .0067
        p = V[T[i, 0]][:, None] + (V[T[i, 1]] - V[T[i, 0]])[:, None] * g[None, :, :1] + (V[T[i, 2]] - V[T[i, 0]])[:, None] * g[None, :, 1:]
        p, m = p.reshape(-1, 3), np.repeat(fn[i], len(g), 0)
        key = np.floor(p / (step * .8)).astype(np.int64)
        u = np.unique(key[:, 0] * 10007 * 10007 + key[:, 1] * 10007 + key[:, 2], return_index=True)[1]
        p, m = p[u], m[u]
        h, d, *_ = R.hit(p - m * .0004, -m, deep)
        d = np.where(h >= 0, d - .0005, deep)
        for q in np.arange(step, deep + 1e-6, step):
            out.append((p - m * q)[d >= q])
    return np.concatenate(out)


def near(shape, lo, h, P, reach, fill):
    """How far each grid point is from P, worked out only within `reach`."""
    m = np.zeros(shape, bool)
    i = np.round((P - lo) / h).astype(int)
    i = i[np.all((i >= 0) & (i < shape), 1)]
    m[tuple(i.T)] = True
    m = ndimage.distance_transform_edt(~m) * h <= reach + h
    d = np.full(shape, fill, np.float32)
    k = np.argwhere(m)
    d[m] = cKDTree(P).query(k * h + lo, workers=-1)[0]
    return d


def skin(V, T, lo, hi, h=.006, r=.012, seed=None, fine=.003, extra=None):
    """The skin of the parts V, T as seen from the air at `seed` (a corner of the box when left out). Returns points and triangles."""
    lo, hi = np.array(lo, float), np.array(hi, float)
    shape = tuple(np.round((hi - lo) / h).astype(int) + 1)
    t = V[T]
    T = T[np.all((t.max(1) > lo - .05) & (t.min(1) < hi + .05), 1)]
    P = spots(V, T, fine)
    if extra is not None and len(extra):
        P = np.concatenate([P, extra])
    P = P[np.all((P > lo - .04) & (P < hi + .04), 1)]
    d = near(shape, lo, h, P, r + 3 * h, 1.)
    air, _ = ndimage.label(d > r)
    at = tuple(np.round((np.array(seed) - lo) / h).astype(int)) if seed is not None else (-1, -1, -1)
    out = air == air[at]
    f = np.where(out | (d <= r), d, r * .5)
    v, tri, _, _ = marching_cubes(np.minimum(f, r + 2 * h), r)
    Q = spots(v * h + lo, tri, fine)
    e = near(shape, lo, h, Q, r + 3 * h, 1.)
    e[out] = 0
    v, tri, n, _ = marching_cubes(np.minimum(e, r + 2 * h), r)
    v = v * h + lo
    # Triangles face the air.
    fn = np.cross(v[tri[:, 1]] - v[tri[:, 0]], v[tri[:, 2]] - v[tri[:, 0]])
    c = v[tri].mean(1)
    fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    s = np.arange(0, len(tri), 97)
    tree = cKDTree(Q)
    if np.mean(tree.query(c[s] + fn[s] * r * .5)[0] < tree.query(c[s] - fn[s] * r * .5)[0]) < .5:
        tri = tri[:, ::-1]
    return v, tri
