"""Rounds off three things of a finished car that one sees from the seat and that the ready-made models draw with a handful of corners: the rim of
the steering wheel, the gear lever and the inner mirror, which also gets real glass. Works on <car>.bytes itself, only on its finest version,
and keeps everything else. python3 fittings.py [car...]   (once for each newly made car, before marks.py)"""
import os
import struct
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from marks import CARS, P

LEVERS = ("executive_sedan", "sport_sedan", "grand_tourer", "hot_hatchback")
MOST = 11750        # triangles of a whole car close by (Tests/EditMode/CarTests.cs)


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


def ring(C, a, b, axis, R, r, n, k):
    """A round tube in a circle."""
    V, N, T = [], [], []
    for i in range(n):
        t = 2 * np.pi * i / n
        o = a * np.cos(t) + b * np.sin(t)
        for j in range(k):
            f = 2 * np.pi * j / k
            m = o * np.cos(f) + axis * np.sin(f)
            V.append(C + o * R + m * r); N.append(m)
            q, w = i * k + j, i * k + (j + 1) % k
            e, z = (i + 1) % n * k + j, (i + 1) % n * k + (j + 1) % k
            T += [[q, e, z], [q, z, w]]
    return np.array(V), np.array(N), np.array(T)


def lathe(C, up, side, fore, rows, k):
    """Turned on an axis: rows of (height, radius)."""
    V, N, T = [], [], []
    for i, (h, r) in enumerate(rows):
        lo, hi = rows[max(0, i - 1)], rows[min(len(rows) - 1, i + 1)]
        s = np.array([hi[0] - lo[0], -(hi[1] - lo[1])]); s = s / max(1e-6, np.linalg.norm(s))
        for j in range(k):
            f = 2 * np.pi * j / k
            o = side * np.cos(f) + fore * np.sin(f)
            V.append(C + up * h + o * r); N.append(o * s[0] + up * s[1])
            if i + 1 < len(rows):
                a, b = i * k + j, i * k + (j + 1) % k
                T += [[a, a + k, b + k], [a, b + k, b]]
    return np.array(V), np.array(N), np.array(T)


def mirror(C, right, up, back, w, h):
    """A slim shell with a rim round its glass; back looks at the driver."""
    k = 8
    f = (np.arange(k) + .5) * 2 * np.pi / k
    line = np.stack([np.sign(np.cos(f)) * np.abs(np.cos(f)) ** .45 * w, np.sign(np.sin(f)) * np.abs(np.sin(f)) ** .6 * h], 1)
    at = lambda q, z: C + q[:, :1] * right + q[:, 1:] * up + back * z
    out = line / np.linalg.norm(line, axis=1)[:, None]
    n = out[:, :1] * right + out[:, 1:] * up
    V = np.concatenate([at(line * [.9, .82], .004), at(line, .002), at(line, -.012), at(line * [.62, .5], -.034), at(line * [.9, .82], .003)])
    N = np.concatenate([np.tile(back, (k, 1)), n * .7 + back * .7, n * .9 - back * .4, n * .3 - back * .95, np.tile(back, (k, 1))])
    T = []
    for i in range(3):
        for j in range(k):
            a, b = i * k + j, i * k + (j + 1) % k
            T += [[a, a + k, b + k], [a, b + k, b]]
    T += [[3 * k, 3 * k + j, 3 * k + j + 1] for j in range(1, k - 1)]
    glass = [[4 * k, 4 * k + j, 4 * k + j + 1] for j in range(1, k - 1)]
    return V, N, np.array(T), np.array(glass)


def fit(n):
    head, p, solid, glass, e, tail = load(n)
    V, N, C = p["v"].astype(float), p["n"][:, :3] / 32767., p["c"][:, 0]
    leather, chrome = spots(n)
    turn = np.sign((np.cross(V[solid[:, 1]] - V[solid[:, 0]], V[solid[:, 2]] - V[solid[:, 0]]) * N[solid].mean(1)).sum(1).mean())
    part, keep, new = pieces(V, solid), np.ones(len(solid), bool), []

    def box(q): v = V[solid[q].ravel()]; return v.min(0), v.max(0)

    # The rim is the biggest loose piece of the steering wheel.
    ids = np.unique(part[C[solid[:, 0]] == 5])
    rim = part == max(ids, key=lambda k: (part == k).sum())
    v = V[np.unique(solid[rim])]
    mid = v.mean(0)
    a, b, axis = np.linalg.svd(v - mid)[2]
    lo, hi = ((v - mid) @ a).min(), ((v - mid) @ a).max()
    mid = mid + a * (lo + hi) / 2 + b * (((v - mid) @ b).min() + ((v - mid) @ b).max()) / 2
    far = np.linalg.norm((v - mid) - np.outer((v - mid) @ axis, axis), axis=1)
    thick = (far.max() - far.min()) / 2
    print("   ", n, "rim", rim.sum(), "triangles, radius", far.max().round(3), "tube", thick.round(4))
    keep &= ~rim
    thick = np.clip(thick, .012, .016)
    new.append((*ring(mid, a, b, axis, far.max() - thick, thick, 24, 5), leather, 5))

    # The mirror is a flat loose piece under the front of the roof.
    seen = [k for k in np.unique(part) if (part == k).sum() < 40]
    found = []
    for k in seen:
        lo, hi = box(part == k)
        if C[solid[part == k][0, 0]] == 0 and abs(lo[0] + hi[0]) < .08 and .16 < hi[0] - lo[0] < .32 and lo[1] > .78 * V[C == 0][:, 1].max() and lo[2] > -.15: found.append((k, lo, hi))
    if found:
        lo, hi = np.min([f[1] for f in found], 0), np.max([f[2] for f in found], 0)
        for f in found: keep &= part != f[0]
        # Turned to the driver, who sits left of it (x below 0) and lower.
        back = np.array([-.24, -.16, -1.]); back /= np.linalg.norm(back)
        right = np.cross([0, 1., 0], back); right /= np.linalg.norm(right)
        up = np.cross(back, right)
        mv, mn, mt, mg = mirror((lo + hi) / 2, right, up, back, min(.118, (hi[0] - lo[0]) / 2), .031)
        new += [(mv, mn, mt, leather, 0), (mv, mn, mg, chrome, 0)]
    print("   ", n, "mirror", len(found))

    if n in LEVERS:
        t = V[solid]
        near = (np.abs(t[..., 0]) < .055).all(1) & (t[..., 1] > .46).all(1) & (t[..., 1] < .70).all(1) & (t[..., 2] > .05).all(1) & (t[..., 2] < .24).all(1) & (C[solid[:, 0]] == 0)
        v = t[near].reshape(-1, 3)
        lo, hi = v.min(0), v.max(0)
        keep &= ~near
        foot = np.array([(lo[0] + hi[0]) / 2, lo[1] - .012, (lo[2] + hi[2]) / 2 - .01])
        tall = max(.115, hi[1] - foot[1])
        up = np.array([0, 1., -.16]); up /= np.linalg.norm(up)
        side, fore = np.array([1., 0, 0]), np.cross([1., 0, 0], up)
        new.append((*lathe(foot, up, side, fore, [(0, .042), (tall * .30, .020), (tall * .42, .009)], 6), leather, 0))
        new.append((*lathe(foot, up, side, fore, [(tall * .40, .0065), (tall * .72, .0065)], 5), chrome, 0))
        new.append((*lathe(foot, up, side, fore, [(tall * .68, .010), (tall * .80, .0215), (tall * .93, .021), (tall * 1.0, .010), (tall * 1.005, .0005)], 6), leather, 0))
        print("   ", n, "lever", near.sum(), "triangles at", foot.round(2), "tall", round(tall, 3))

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
    for name in sys.argv[1:] or sorted(f[:-6] for f in os.listdir(CARS) if f.endswith(".bytes") and not f.endswith("_sheets.bytes") and f != "bay.bytes"):
        fit(name)
