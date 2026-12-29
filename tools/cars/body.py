"""From the smooth skin to a car body: pockets for grille and lamps, wheel arches, windows cut out, doors apart.

The skin can be pointed at in three flat ways:
  s, z  round the car at bumper height: s = 0 in the middle of the nose, along the side, to the middle of the tail
  x, z  seen from the side (windows, arches, doors)
  x, y  seen from above (bonnet, windscreen, roof)
Every detail is an outline in one of them (kinds.py).
"""
import numpy as np
from scipy.spatial import cKDTree

import flat
import shell as sh


class Body:
    def __init__(b, c, level=5):
        b.c = c
        b.V, b.T = sh.shell(c, level)
        b.half = c["wheelbase"] / 2
        b.seen = {}
        # The way round the car.
        zz = c.get("round_at", .6)
        V, T = b.V, b.T
        d = V[T][:, :, 2] - zz
        hit = np.flatnonzero((d.min(1) < 0) & (d.max(1) > 0))
        pts = []
        for i, j in ((0, 1), (1, 2), (2, 0)):
            a, e = d[hit, i], d[hit, j]
            k = a * e < 0
            t = (a / (a - e))[k, None]
            pts.append((V[T[hit[k], i]] * (1 - t) + V[T[hit[k], j]] * t)[:, :2])
        pts = np.concatenate(pts)
        ang = np.arctan2(pts[:, 1] * 2.4, pts[:, 0])
        pts = pts[np.argsort(ang)]
        pts = pts[np.r_[True, np.linalg.norm(np.diff(pts, axis=0), axis=1) > 1e-4]]
        step = np.r_[0, np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1))]
        b.round_len = step[-1]
        g = np.linspace(0, b.round_len, 4000)
        b.round = np.stack([np.interp(g, step, pts[:, 0]), np.interp(g, step, pts[:, 1])], 1)
        b.tree = cKDTree(b.round)
        b.g = g

    def s_of(b, V):
        return b.g[b.tree.query(V[:, :2])[1]]

    def at_s(b, s):
        return np.array([np.interp(s, b.g, b.round[:, 0]), np.interp(s, b.g, b.round[:, 1])]).T

    def s_side(b, x):
        """s of a place x along the car's side."""
        mid = (b.round[:, 1] > b.round[:, 1].max() * .8)
        return float(np.interp(-x, -b.round[mid, 0], b.g[mid]))

    def flat(b, V, way):
        """V as points on one of the flat views; the last few are kept, they cost time."""
        k = (id(V), len(V), way)
        if k not in b.seen:
            if len(b.seen) > 12:
                b.seen.clear()
            b.seen[k] = (b.lay(V, way), V)
        return b.seen[k][0]

    def lay(b, V, way):
        if way == "round":
            return np.stack([b.s_of(V), V[:, 2]], 1)
        if way == "tail":
            return np.stack([b.round_len - b.s_of(V), V[:, 2]], 1)
        if way == "side":
            return V[:, [0, 2]]
        return V[:, [0, 1]]

    def apply(b, name, V, N):
        """Which points an outline speaks to, so a window outline does not cut the floor."""
        return b.apply_way(b.c["shapes"][name][0], V, N)

    def apply_way(b, way, V, N):
        if way in ("round", "tail"):
            return N[:, 2] < .75
        if way == "side":
            return (V[:, 1] > .3) & (N[:, 1] > .15)
        return N[:, 2] > .12

    def dist(b, name, V, N, reach=.5):
        way, pts = b.c["shapes"][name][:2]
        poly = b.poly(name)
        d = flat.distance(b.flat(V, way), poly, reach=reach)
        return np.where(b.apply(name, V, N), d, 9.)

    def poly(b, name):
        way, pts = b.c["shapes"][name][:2]
        if callable(pts):
            pts = pts(b)
        return pts if isinstance(pts, np.ndarray) else flat.outline(pts)

    def fold(b, line, V, N):
        """Height above a pressed line on the car's side; high up where the line does not reach."""
        p = np.array(line, float)
        h = V[:, 2] - sh.line(line, True)(V[:, 0])
        return np.where((V[:, 1] > .3) & (N[:, 1] > .1) & (V[:, 0] > p[0, 0]) & (V[:, 0] < p[-1, 0]), h, .5)

    def sculpt(b):
        V, T = b.V, b.T
        N = sh.normals(V, T)
        b.smooth_n = N
        move = np.zeros(len(V))
        r = b.c["wheel"] + b.c.get("arch", .05)
        b.arch = r
        for x in (b.half, -b.half):
            d = np.hypot(V[:, 0] - x, V[:, 2] - b.c["wheel"]) - r
            on = (V[:, 1] > .4)
            lip = b.c.get("lip", (.012, .05))
            # A muscle over the wheel that runs out softly, and a crisp rolled edge.
            move += np.where(on, lip[0] * (1 - flat.soft(d, .012, lip[1])) - .010 * (1 - flat.soft(d, -.004, .009)), 0)
        for f in b.c.get("folds", []):
            # A pressed line: the skin dips under it and comes back further down. The line itself stays a crisp edge (skin.py).
            line, lift, reach = f
            d = -b.fold(line, V, N)
            x0, x1 = line[0][0], line[-1][0]
            ends = flat.soft(V[:, 0], x0, x0 + .7) * (1 - flat.soft(V[:, 0], x1 - .7, x1))
            t = np.clip(d, 0, .6) / reach
            move -= lift * t * np.exp(1 - t) * ends
        b.V = V + N * move[:, None]
        b.V[np.abs(V[:, 1]) < 1e-6, 1] = 0
        b.N = sh.normals(b.V, b.T)
        return b
