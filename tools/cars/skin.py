"""Cuts the pressed skin into panels, glass, lamps and doors, and makes light versions whose edges still meet."""
import numpy as np

import flat
import lighten
import shell as sh

# What a piece of skin is.
PAINT, SIDE_GLASS, WINDSCREEN, REAR_GLASS, HEAD_LAMP, TAIL_LAMP, GRILLE, INTAKE, VENT, PLATE, SKIRT, PILLAR = range(12)
NAMES = {"side_glass": SIDE_GLASS, "windscreen": WINDSCREEN, "rear_glass": REAR_GLASS, "head_lamp": HEAD_LAMP, "tail_lamp": TAIL_LAMP,
         "grille": GRILLE, "intake": INTAKE, "vent": VENT, "plate": PLATE, "skirt": SKIRT, "pillar": PILLAR}
DOORS = ("front_door", "rear_door")


class Skin:
    def __init__(k, b):
        c = b.c
        k.b = b
        V, T, N, S = b.V, b.T, b.N, b.smooth_n
        what = np.zeros(len(T), int)
        door = np.zeros(len(T), int)
        fold = np.zeros(len(T), int)

        def divide(f):
            nonlocal V, T, N, S, what, door, fold
            V, T, f, (N, S), src = flat.cut(V, T, f, (N, S))
            what, door, fold = what[src], door[src], fold[src]
            return ~flat.side(T, f)

        for x in (b.half, -b.half):
            d = np.hypot(V[:, 0] - x, V[:, 2] - c["wheel"]) - b.arch
            d = np.where(V[:, 1] > .4, d, .5)
            inside = divide(d)
            T, what, door, fold = T[~inside], what[~inside], door[~inside], fold[~inside]
        for name, w in NAMES.items():
            if name not in c["shapes"]:
                continue
            inside = divide(b.dist(name, V, S))
            what[inside & (what == SIDE_GLASS) if w == PILLAR else inside] = w
        for i, name in enumerate(DOORS):
            if name in c["shapes"]:
                inside = divide(b.dist(name, V, S))
                door[inside & (what != WINDSCREEN)] = i + 1
        for i, f in enumerate(c.get("folds", [])):
            under = divide(b.fold(f[0], V, S))
            fold += under * (1 << i)
        # The sheet has the front half and the rear half of the way round the car in two strips.
        half = divide(V[:, 0] - c["split"]).astype(int)
        S = S / np.linalg.norm(S, axis=1)[:, None]
        # On a pressed line every point has two directions, one for each side of it.
        key = T + fold[:, None] * len(V)
        u, inv = np.unique(key, return_inverse=True)
        T = inv.reshape(-1, 3)
        V, S = V[u % len(V)], S[u % len(V)]
        k.V, k.T, k.N, k.S, k.what, k.door, k.fold, k.half = V, T, sh.normals(V, T), S, what, door, fold, half

    def light(k, target, error, weight=.004, doors=True):
        """A light version: points, triangles, normals, and per triangle what it is, its door and its half of the sheet."""
        part = k.what * 8 + (k.door if doors else 0) * 2 + k.half
        key = k.T + part[:, None] * len(k.V)
        u, inv = np.unique(key, return_inverse=True)
        T = inv.reshape(-1, 3)
        old = u % len(k.V)
        p = u // len(k.V)
        T2, err = lighten.lighten(k.V[old], T, k.N[old], target, error, weight, even=False)
        used, inv = np.unique(T2, return_inverse=True)
        T2 = inv.reshape(-1, 3)
        old, p = old[used], p[used]
        q = p[T2[:, 0]]
        return dict(V=k.V[old], T=T2, N=k.N[old], S=k.S[old], what=q // 8, door=q // 2 % 4, half=q % 2, error=err)


def rim(T, V=None):
    """Edges used by one triangle only, in the triangle's direction."""
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]])
    n = E.max() + 1
    fwd = E[:, 0] * n + E[:, 1]
    back = E[:, 1] * n + E[:, 0]
    return E[~np.isin(fwd, back)]
