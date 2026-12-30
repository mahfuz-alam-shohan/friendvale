"""Puts the light parts together: four versions from near to far, in the game's directions (x right, y up, z forward)."""
import struct

import numpy as np

from trim import lighten, pack
from paint import tangents

GLASS = 16


def lamps(car, V):
    """How near a point is to the front lamps, the tail lamps and the indicators."""
    from scipy.spatial import cKDTree
    from hull import spots
    out = np.zeros((len(V), 3))
    v, _, _, t, m = car.soup("Body")
    front = np.isin(m, ["LED", "Projector", "Lens", "Lens_Smoke", "LED_White"]) & (v[t].mean(1)[:, 2] > 0)
    for k, w in enumerate((front, np.isin(m, ["LED_Red", "Lens_Red"]) | ((m == "Lens_Smoke") & (v[t].mean(1)[:, 2] < 0)), np.isin(m, ["Lamp_Amber", "LED_Amber"]))):
        if w.any():
            d = cKDTree(spots(v, t[w], .008)).query(V * [1, 1, 1])[0]
            out[:, k] = d < .05
    return out


def lighter(V, T, N, U, n, error=.05, weight=.004):
    if len(T) <= n:
        return T
    A = np.concatenate([N, U * 2.], 1)
    return lighten(V, T, A, n, error=error, weight=weight, prune=True, even=False)[0]


def put(out, V, T, N, U, X, side, bone, lamp, glass=None, kind=0):
    k = sum(len(o[0]) for o in out)
    c = np.concatenate([np.full((len(V), 1), float(bone)), lamp * 255 if lamp is not None else np.zeros((len(V), 3))], 1)
    out.append((V, N, U, np.concatenate([X, side[:, None]], 1), c, np.full(len(V), kind), T + k, np.zeros(len(T), bool) if glass is None else glass))


# How many triangles of each part every version keeps, near to far. `away` is the outside made light on its own.
WANT = [dict(ext=9999, int=1750, wheel=9999, tyre=9999, rim=9999, steer=9999, wiper=9999),
        dict(ext=760, int=300, tyre=130, steer=60, cap=99),
        dict(away=9999, tyre=56, cap=99),
        dict(away=130, cap=99)]


def build(car, name, parts, clear, colour):
    """Every version is points, direction, sheet place, sheet direction, marks, solid triangles, window triangles."""
    import doors
    from paint import panes
    size = len(colour)
    at = {n: car.at[n] for n in ("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR", "Steering_Wheel")}
    seen_through = (np.minimum(clear["ext"][0], clear["away"][0]), clear["ext"][1] | clear["away"][1])
    out = []
    for level, w in enumerate(WANT):
        o = []
        for part, (V, T, N, U) in parts.items():
            if part not in w:
                continue
            X, side = tangents(V, T, N, U)
            T = lighter(V, T, N, U, w[part])
            if part in ("ext", "away"):
                glass = panes(U, T, seen_through, size)
                L = lamps(car, V)
                put(o, V, T, N, U, X, side, 0, L, glass, 1)
                M = np.array([-1., 1, 1])
                put(o, V * M, T[:, ::-1], N * M, U, X * M, -side, 0, L, glass, 1)
            elif part in ("wheel", "tyre", "rim", "cap"):
                for b, node in enumerate(("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR")):
                    # The other side's wheels are mirrored, so that their spokes run the same way round.
                    M = np.array([1., 1, 1]) if b % 2 == 0 else np.array([-1., 1, 1])
                    put(o, V * M + at[node][:3, 3], T if b % 2 == 0 else T[:, ::-1], N * M, U, X * M, side * M[0], 1 + b, None)
            elif part == "steer":
                A = at["Steering_Wheel"]
                put(o, V @ A[:3, :3].T + A[:3, 3], T, N @ A[:3, :3].T, U, X @ A[:3, :3].T, side, 5, None)
            else:
                put(o, V, T, N, U, X, side, 0, None, None, 2 if part == "int" else 0)
        m = {k: np.concatenate([q[i] for q in o]) for i, k in enumerate(("V", "N", "U", "X", "C", "kind", "T", "G"))}
        if level == 0 and name in doors.GAPS:
            m = doors.open_up(car, name, m, colour)
        V, N, U, X, C, T, G = (m[k] for k in ("V", "N", "U", "X", "C", "T", "G"))
        # Window points carry their own mark, so they are never shared with bodywork.
        g = np.unique(T[G])
        to = np.arange(len(V)); to[g] = len(V) + np.arange(len(g))
        T = T.copy(); T[G] = to[T[G]]
        V, N, U, X, C = (np.concatenate([q, q[g]]) for q in (V, N, U, X, C))
        C[len(C) - len(g):, 0] += GLASS
        V, T, used = pack(V, T)
        N, U, X, C = N[used], U[used], X[used], C[used]
        F = np.array([-1., 1, 1])
        T = T[:, ::-1]
        out.append(dict(V=V * F, N=N * F, U=U, X=np.concatenate([X[:, :3] * F, -X[:, 3:]], 1), C=C, solid=T[~G] if level < 2 else T, glass=T[G] if level < 2 else T[:0]))
    return out


def write(path, levels, numbers, errors):
    """numbers: a list of floats the game reads first (wheel places and so on)."""
    with open(path, "wb") as f:
        f.write(b"FVC1" + struct.pack("<ii", len(numbers), len(levels)))
        f.write(np.array(numbers, "<f4").tobytes())
        for m, e in zip(levels, errors):
            f.write(struct.pack("<iiif", len(m["V"]), m["solid"].size, m["glass"].size, e))
            p = np.zeros(len(m["V"]), [("v", "<f4", 3), ("n", "<i2", 4), ("x", "<i2", 4), ("c", "u1", 4), ("u", "<u2", 2)])
            p["v"] = m["V"]
            p["n"][:, :3] = np.round(m["N"].clip(-1, 1) * 32767)
            p["x"] = np.round(m["X"].clip(-1, 1) * 32767)
            p["c"] = np.round(m["C"])
            p["u"] = np.round(m["U"].clip(0, 1) * 65535)
            f.write(p.tobytes())
            f.write(np.concatenate([m["solid"].ravel(), m["glass"].ravel()]).astype("<u2").tobytes())


def under(m, lo, hi):
    """The soft dark patch on the ground under a car, drawn with its windows (part 8): full in the middle, nothing outside."""
    x, z = [lo[0] - .32, lo[0] + .30, hi[0] - .30, hi[0] + .32], [lo[2] - .32, lo[2] + .42, hi[2] - .42, hi[2] + .32]
    n, first = 16, len(m["V"])
    V = np.array([[a, .015, b] for b in z for a in x])
    C = np.zeros((n, 4)); C[:, 0] = 8 + 16
    C[[5, 6, 9, 10], 1] = 255
    T = []
    for j in range(3):
        for i in range(3):
            a, b, c, d = j * 4 + i, j * 4 + i + 1, j * 4 + i + 5, j * 4 + i + 4
            T += [[a, d, c], [a, c, b]] if (i == j or (i, j) == (1, 1)) or {i, j} & {1} else [[a, d, b], [b, d, c]]
    add = dict(V=V, N=np.tile([0, 1., 0], (n, 1)), X=np.tile([1., 0, 0, 1], (n, 1)), C=C, U=np.zeros((n, 2)))
    m = dict(m, **{k: np.concatenate([m[k], v]) for k, v in add.items()})
    m["glass"] = np.concatenate([np.array(T) + first, m["glass"].reshape(-1, 3)])
    return m


def numbers(car, name, levels):
    """What Car.cs needs to know: axles, wheel size, steering column, the box round the car."""
    import doors
    fl, rl, st = car.at["Wheel_FL"], car.at["Wheel_RL"], car.at["Steering_Wheel"]
    v = car.soup("Wheel_FL")[0]
    lean = np.arctan2(st[2, 1], st[1, 1])
    lo, hi = levels[0]["V"].min(0), levels[0]["V"].max(0)
    return [fl[0, 3], fl[1, 3], fl[2, 3], rl[2, 3], v[:, 1].max(), -st[0, 3], st[1, 3], st[2, 3], -lean, *lo, *hi, *(doors.hinge(name, levels[0]["V"] * [-1, 1, 1]) if name in doors.GAPS else (0, 0))]
