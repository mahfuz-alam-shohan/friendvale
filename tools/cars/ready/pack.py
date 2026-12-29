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


def put(out, V, T, N, U, X, side, bone, lamp, glass=None):
    k = sum(len(o[0]) for o in out)
    c = np.concatenate([np.full((len(V), 1), bone), lamp * 255 if lamp is not None else np.zeros((len(V), 3))], 1)
    out.append((V, N, U, np.concatenate([X, side[:, None]], 1), c, T + k, np.zeros(len(T), bool) if glass is None else glass))


def build(car, parts, panes, mirror_x=True):
    """Every version is points, direction, sheet place, sheet direction, marks, solid triangles, window triangles."""
    want = [dict(ext=9999, away=0, int=9999, wheel=9999, tyre=9999, rim=9999, steer=9999, wiper=9999, cap=0),
            dict(ext=850, away=0, int=340, wheel=0, tyre=130, rim=0, steer=60, wiper=0, cap=99),
            dict(ext=0, away=9999, int=0, wheel=0, tyre=56, rim=0, steer=0, wiper=0, cap=99),
            dict(ext=0, away=130, int=0, wheel=0, tyre=0, rim=0, steer=0, wiper=0, cap=99)]
    at = {n: car.at[n] for n in ("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR", "Steering_Wheel")}
    out = []
    for level, w in enumerate(want):
        o = []
        for name, (V, T, N, U) in parts.items():
            if not w[name]:
                continue
            X, side = tangents(V, T, N, U)
            glass = panes[name] if name in panes else np.zeros(len(T), bool)
            if name in panes and len(T) > w[name]:
                # Windows and bodywork are made light together, then told apart again.
                a = lighter(V, T, N, U, w[name])
                import paint
                T, glass = a, paint.panes(U, a, panes_map, panes_size)
            else:
                T = lighter(V, T, N, U, w[name])
            if name in panes:
                L = lamps(car, V)
                put(o, V, T, N, U, X, side, 0, L, glass)
                M = np.array([-1., 1, 1])
                put(o, V * M, T[:, ::-1], N * M, U, X * M, -side, 0, L, glass)
            elif name in ("wheel", "tyre", "rim", "cap"):
                for b, node in enumerate(("Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR")):
                    A = at[node]
                    # The other side's wheels are mirrored, so that their spokes run the same way round.
                    M = np.array([1., 1, 1]) if b % 2 == 0 else np.array([-1., 1, 1])
                    put(o, V * M + A[:3, 3], T if b % 2 == 0 else T[:, ::-1], N * M, U, X * M, side * M[0], 1 + b, None)
            elif name == "steer":
                A = at["Steering_Wheel"]
                put(o, V @ A[:3, :3].T + A[:3, 3], T, N @ A[:3, :3].T, U, X @ A[:3, :3].T, side, 5, None)
            else:
                put(o, V, T, N, U, X, side, 0, None)
        V, N, U, X, C = (np.concatenate([q[k] for q in o]) for k in range(5))
        T, G = np.concatenate([q[5] for q in o]), np.concatenate([q[6] for q in o])
        # Window points carry their own mark, so they are never shared with bodywork.
        g = np.unique(T[G])
        to = np.arange(len(V)); to[g] = len(V) + np.arange(len(g))
        T = T.copy(); T[G] = to[T[G]]
        V, N, U, X, C = (np.concatenate([q, q[g]]) for q in (V, N, U, X, C))
        C[-len(g):, 0] += GLASS
        used = np.unique(T); to = np.full(len(V), -1); to[used] = np.arange(len(used))
        V, N, U, X, C, T = V[used], N[used], U[used], X[used], C[used], to[T]
        F = np.array([-1., 1, 1])
        out.append(dict(V=V * F, N=N * F, U=U, X=np.concatenate([X[:, :3] * F, -X[:, 3:]], 1), C=C, solid=T[~G][:, ::-1] if level < 2 else T[:, ::-1], glass=T[G][:, ::-1] if level < 2 else T[:0]))
    return out


panes_map, panes_size = None, 0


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


def numbers(car, levels):
    """What Car.cs needs to know: axles, wheel size, steering column, the box round the car."""
    fl, rl, st = car.at["Wheel_FL"], car.at["Wheel_RL"], car.at["Steering_Wheel"]
    v = car.soup("Wheel_FL")[0]
    lean = np.arctan2(st[2, 1], st[1, 1])
    lo, hi = levels[0]["V"].min(0), levels[0]["V"].max(0)
    return [fl[0, 3], fl[1, 3], fl[2, 3], rl[2, 3], v[:, 1].max(), -st[0, 3], st[1, 3], st[2, 3], -lean, *lo, *hi]
