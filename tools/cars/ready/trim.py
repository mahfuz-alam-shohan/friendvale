"""Keeps the part of a skin somebody can see, then makes it light."""
import os
import sys

import numpy as np
import trimesh
from embreex import rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
from lighten import lighten


class Rays:
    def __init__(s, V, T):
        s.V, s.T = np.asarray(V, np.float32), np.asarray(T, np.int32)
        s.scene = rtcs.EmbreeScene()
        TriangleMesh(s.scene, s.V, s.T)

    def hit(s, O, D, reach=1e9):
        """Triangle, distance and place within the triangle (u, v) of the first hit; triangle -1 for none."""
        r = s.scene.run(np.ascontiguousarray(O, np.float32), np.ascontiguousarray(D, np.float32), output=True)
        i = r["primID"].astype(int)
        i[(r["geomID"] < 0) | (r["tfar"] > reach)] = -1
        return i, r["tfar"], r["u"], r["v"]


def ball(n):
    k = np.arange(n) + .5
    y = 1 - 2 * k / n
    a = np.pi * (1 + 5 ** .5) * k
    q = np.sqrt(1 - y * y)
    return np.stack([np.cos(a) * q, y, np.sin(a) * q], 1)


def face(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    a = np.linalg.norm(n, axis=1)
    return n / np.maximum(a, 1e-14)[:, None], a / 2


def smooth(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    N = np.zeros_like(V)
    for k in range(3):
        for a in range(3):
            N[:, a] += np.bincount(T[:, k], n[:, a], len(V))
    return N / np.maximum(1e-14, np.linalg.norm(N, axis=1))[:, None]


def seen(V, T, blockers, low=-.12, rays=160, reach=4.):
    """True for triangles from which the open air can be seen, at least at the angle `low` below level."""
    n, _ = face(V, T)
    c = V[T].mean(1) + n * .0015
    ok = np.zeros(len(T), bool)
    for d in ball(rays):
        if d[1] < low:
            continue
        i = np.flatnonzero(~ok & (n @ d > .05))
        if len(i):
            h, *_ = blockers.hit(c[i], np.tile(d, (len(i), 1)), reach)
            ok[i[h < 0]] = True
    return ok


def grow(T, keep, n, times):
    for _ in range(times):
        p = np.zeros(n, bool)
        p[T[keep].ravel()] = True
        keep = p[T].any(1)
    return keep


def pack(V, T):
    u = np.unique(T)
    to = np.full(len(V), -1)
    to[u] = np.arange(len(u))
    return V[u], to[T], u


def drop_crumbs(V, T, small, whole=False):
    """Leaves out loose bits smaller than `small` square metres; with `whole` only says which triangles stay."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    g = coo_matrix((np.ones(len(T) * 2), (np.r_[T[:, 0], T[:, 1]], np.r_[T[:, 1], T[:, 2]])), (len(V), len(V)))
    _, l = connected_components(g, False)
    a = np.bincount(l[T[:, 0]], face(V, T)[1], l.max() + 1)
    keep = a[l[T[:, 0]]] > small
    return keep if whole else T[keep]
