"""Three things of a finished car that one sees from the seat and that are too small to come out well in a skin of few triangles: the rim of
the steering wheel, the gear lever and the inner mirror. They are the maker's own pieces, only lighter, put in place of what make.py left of
them; the mirror gets glass. Works on <car>.bytes itself, only on its finest version, and touches nothing else.
python3 fittings.py <folder with the ready-made .glb files> [car...]   (once for each newly made car, before marks.py)"""
import os
import struct
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
from lighten import lighten
from marks import CARS, P
from source import Car

MODELS = ""
MOST = 12100        # triangles of a whole car close by (Tests/EditMode/CarTests.cs)


def load(n):
    d = open(f"{CARS}/{n}.bytes", "rb").read()
    a = 12 + 4 * struct.unpack("<i", d[4:8])[0]
    p, s, g, e = struct.unpack("<iiif", d[a:a + 16])
    b = a + 16 + p * P.itemsize
    T = np.frombuffer(d, "<u2", s + g, b).astype(int)
    return d[:a], np.frombuffer(d, P, p, a + 16).copy(), T[:s].reshape(-1, 3), T[s:].reshape(-1, 3), e, d[b + 2 * (s + g):]


def save(n, head, p, solid, glass, e, tail):
    with open(f"{CARS}/{n}.bytes", "wb") as f:
        f.write(head + struct.pack("<iiif", len(p), solid.size, glass.size, e) + p.tobytes() + np.r_[solid.ravel(), glass.ravel()].astype("<u2").tobytes() + tail)


def pieces(V, T):
    key = np.unique(V.round(4), axis=0, return_inverse=True)[1].ravel()
    t, m = key[T], key.max() + 1
    g = coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (m, m))
    return connected_components(g, False)[1][t[:, 0]]


def spots(n):
    """Places on the car's own sheet that are evenly black leather and evenly chrome."""
    c = np.asarray(Image.open(f"{CARS}/{n}_color.png").convert("RGBA")).astype(float)
    s = np.asarray(Image.open(f"{CARS}/{n}_surface.png").convert("RGBA").resize(c.shape[1::-1])).astype(float)
    def even(want_c, want_s, weight):
        off = np.abs(c[..., :3] - want_c).sum(2) + np.abs(c[..., 3] - 128) * 2
        off += (np.abs(s - want_s) * weight).sum(2)
        y, x = np.unravel_index(np.argmin(uniform_filter(np.minimum(off, 400), 9, mode="constant", cval=400)), off.shape)
        print("   ", n, "at", x, y, "colour", c[y, x], "surface", s[y, x])
        return np.array([(x + .5) / c.shape[1], 1 - (y + .5) / c.shape[0]])
    flat = np.array([128, 128, 0, 70.]), np.array([1.5, 1.5, 2, .6])
    return even(np.array([12, 12, 13.]), *flat), even(np.array([205, 206, 208.]), np.array([128, 128, 245, 235.]), np.array([1.5, 1.5, 1, 1]))


def own(car, node, material, inside, many):
    """The maker's own piece, with fewer triangles: V, N, T in the game's space. inside(low, high) says which loose piece."""
    A = car.at[node] if node != "Body" else np.eye(4)
    for p in car.parts[node]:
        if p["material"] != material: continue
        V, N = p["V"] @ A[:3, :3].T + A[:3, 3], p["N"] @ A[:3, :3].T
        l = pieces(V, p["T"])
        for k in np.unique(l):
            t = p["T"][l == k]
            v = V[t.ravel()]
            if not inside(v.min(0), v.max(0), len(t)): continue
            use, t = np.unique(t, return_inverse=True)
            t = t.reshape(-1, 3)
            t = lighten(V[use], t, N[use], many, error=.2, weight=.004, even=False)[0] if len(t) > many else t
            keep, t = np.unique(t, return_inverse=True)
            M = np.array([-1., 1, 1])
            return V[use][keep] * M, N[use][keep] * M, t.reshape(-1, 3)[:, ::-1]
    return None


def pane(V, N):
    """Glass in the mirror's case: its flat side towards the driver, drawn in by a rim's width."""
    from scipy.spatial import ConvexHull
    v = V[N[:, 2] < -.8]
    back = np.array([0, 0, v[:, 2].min() - .0012])
    c = (v[:, :2].min(0) + v[:, :2].max(0)) / 2
    h = v[ConvexHull(v[:, :2]).vertices][:, :2] - c
    half = np.abs(h).max(0)
    h = h * ((half - .007) / half) + c
    P = np.c_[h, np.zeros(len(h))] + back
    return P, np.tile([0, 0, -1.], (len(P), 1)), np.array([[0, i, i + 1] for i in range(1, len(P) - 1)])


def turned(q, c, R):
    return (q[0] - c) @ R.T + c, q[1] @ R.T, q[2]


def fit(n):
    head, p, solid, glass, e, tail = load(n)
    V, N, C = p["v"].astype(float), p["n"][:, :3] / 32767., p["c"][:, 0]
    leather, chrome = spots(n)
    car = Car(f"{MODELS}/{n.replace('_', '-')}.glb")
    turn = np.sign((np.cross(V[solid[:, 1]] - V[solid[:, 0]], V[solid[:, 2]] - V[solid[:, 0]]) * N[solid].mean(1)).sum(1).mean())
    part, keep, new = pieces(V, solid), np.ones(len(solid), bool), []

    def box(q): v = V[solid[q].ravel()]; return v.min(0), v.max(0)

    # The rim is the biggest loose piece of the steering wheel.
    ids = np.unique(part[C[solid[:, 0]] == 5])
    keep &= part != max(ids, key=lambda k: (part == k).sum())
    new.append((*own(car, "Steering_Wheel", "Trim", lambda lo, hi, many: many == 880, 330), leather, 5))

    # The inner mirror hangs under the front of the roof; ours is turned a little to the driver, who sits on the left (x below 0) and lower.
    case = own(car, "Body", "Mirror_Case", lambda lo, hi, many: lo[0] > -.2 and hi[0] < .2, 130)
    lo, hi = case[0].min(0), case[0].max(0)
    mid = (lo + hi) / 2
    old = 0
    for k in np.unique(part):
        a, b = box(part == k)
        if (part == k).sum() < 40 and C[solid[part == k][0, 0]] == 0 and (a > lo - .03).all() and (b < hi + .03).all(): keep &= part != k; old += 1
    y, x = np.radians(13), np.radians(7)
    R = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]]) @ np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    new += [(*turned(case, mid, R), leather, 0), (*turned(pane(*case[:2]), mid, R), chrome, 0)]
    # The windscreen's skin caught on the old mirror: there it gets the look of the glass around, or it glints.
    g = np.unique(glass)
    g = g[C[g] == 16]
    d = np.linalg.norm(V[g] - mid, axis=1)
    far = g[(d > .22) & (d < .75) & (V[g][:, 2] > mid[2]) & (np.abs(V[g][:, 0]) < .45)]
    if len(far) > 3:
        m = N[far].mean(0) / np.linalg.norm(N[far].mean(0))
        c = V[far].mean(0)
        flat = np.linalg.svd(V[far] - c)[2][2]
        near = g[d < .17]
        off = (V[near] - c) @ flat
        print("   ", n, "windscreen at the mirror", np.abs(off).max().round(3), "m off its plane")
        p["n"][near, :3] = np.round(m * 32767)
        bent = np.abs(off) > .012
        p["v"][near[bent]] = V[near[bent]] - off[bent, None] * flat
    print("   ", n, "old mirror pieces", old)

    # The gear lever: boot and knob in leather, the stick between them in chrome.
    at = lambda lo, hi: lo[0] > -.06 and hi[0] < .06 and lo[1] > .4 and hi[1] < .95 and lo[2] > .05 and hi[2] < .3
    knob = own(car, "Body", "Trim", lambda lo, hi, many: many == 288 and at(lo, hi), 84)
    if knob:
        boot = own(car, "Body", "Trim", lambda lo, hi, many: many in (44, 128) and at(lo, hi) and hi[1] < knob[0][:, 1].max(), 44)
        stick = own(car, "Body", "Chrome", lambda lo, hi, many: many in (40, 44) and at(lo, hi), 24)
        all_ = np.concatenate([knob[0], boot[0], stick[0]])
        lo, hi = all_.min(0) - .012, all_.max(0) + .012
        t = V[solid]
        near = ((t > lo) & (t < hi)).all((1, 2)) & (t[..., 1].max(1) > boot[0][:, 1].min() + .012) & (C[solid[:, 0]] == 0)
        keep &= ~near
        new += [(*knob, leather, 0), (*boot, leather, 0), (*stick, chrome, 0)]
        print("   ", n, "lever for", near.sum(), "triangles")

    pts, tri, first = [p], [solid[keep]], len(p)
    for v, nn, t, uv, code in new:
        nn = nn / np.linalg.norm(nn, axis=1)[:, None]
        q = np.zeros(len(v), P)
        q["v"] = v
        q["n"][:, :3] = np.round(nn * 32767)
        s = np.cross(nn, [0, 1., .01]); s /= np.maximum(1e-6, np.linalg.norm(s, axis=1))[:, None]
        q["x"][:, :3] = np.round(s * 32767); q["x"][:, 3] = 32767
        q["c"][:, 0] = code
        q["u"] = np.round(np.array([uv[0], uv[1]]) * 65535)
        wrong = (np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]) * nn[t].mean(1)).sum(1) * turn < 0
        t = t.copy(); t[wrong] = t[wrong][:, ::-1]
        pts.append(q); tri.append(t + first); first += len(v)
    p, solid = np.concatenate(pts), np.concatenate(tri)
    # Points nobody uses any more go.
    used = np.unique(np.r_[solid.ravel(), glass.ravel()])
    to = np.zeros(len(p), int); to[used] = np.arange(len(used))
    p, solid, glass = p[used], to[solid], to[glass]
    print(n, len(solid) + len(glass), "triangles,", len(p), "points")
    assert len(solid) + len(glass) <= MOST and len(p) < 65536
    save(n, head, p, solid, glass, e, tail)


if __name__ == "__main__":
    MODELS = sys.argv[1]
    for name in sys.argv[2:] or sorted(f[:-6] for f in os.listdir(CARS) if f.endswith(".bytes") and not f.endswith("_sheets.bytes") and f != "bay.bytes"):
        fit(name)
