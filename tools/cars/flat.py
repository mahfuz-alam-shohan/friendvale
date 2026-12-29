"""Shapes drawn on a car's skin: outlines with rounded corners, how far points are from them, and cutting a mesh along them."""
import numpy as np
from scipy.spatial import cKDTree


def outline(points, step=.004):
    """Closed outline through corners (u, v, radius[, bulge]). bulge bows the side that starts at the corner outward."""
    p = [tuple(q) + (0,) * (4 - len(q)) for q in points]
    n = len(p)
    area = sum(p[i][0] * p[(i + 1) % n][1] - p[(i + 1) % n][0] * p[i][1] for i in range(n))
    turn = 1 if area > 0 else -1
    sides = []
    for i in range(n):
        a, b = np.array(p[i][:2], float), np.array(p[(i + 1) % n][:2], float)
        d = b - a
        l = np.linalg.norm(d)
        out = np.array([d[1], -d[0]]) / l * turn
        k = max(2, int(l / step))
        t = np.linspace(0, 1, k + 1)[:, None]
        sides.append(a + d * t + out * (4 * t * (1 - t)) * p[i][3])
    pts = []
    for i in range(n):
        r = p[(i + 1) % n][2]
        s, q = sides[i], sides[(i + 1) % n]
        if r <= 0:
            sides[i] = s[:-1]
            continue
        # Cut both sides back and join them by a soft bend.
        def cut(c, r):
            d = np.linalg.norm(c - c[0], axis=1)
            j = int(np.searchsorted(d, min(r, d[-1] * .48)))
            return max(1, j)
        a = d0 = np.array(p[(i + 1) % n][:2], float)
        ang = np.arccos(np.clip(np.dot(s[-2] - a, q[1] - a) / np.linalg.norm(s[-2] - a) / np.linalg.norm(q[1] - a), -1, 1))
        back = r / max(.15, np.tan(ang / 2))
        js, jq = cut(s[::-1], back), cut(q, back)
        A, B = s[len(s) - 1 - js], q[jq]
        w = np.cos((np.pi - ang) / 2)
        t = np.linspace(0, 1, max(4, int(np.linalg.norm(A - B) / step) + 2))[:, None]
        den = (1 - t) ** 2 + 2 * w * t * (1 - t) + t ** 2
        bend = ((1 - t) ** 2 * A + 2 * w * t * (1 - t) * d0 + t ** 2 * B) / den
        sides[i] = np.concatenate([s[:len(s) - 1 - js], bend[:-1]])
        sides[(i + 1) % n] = q[jq:] if i + 1 < n else q
        if i + 1 == n:
            # the first side already went into the list whole; drop what the bend replaced
            first = sides[0]
            keep = np.linalg.norm(first - q[0], axis=1) >= np.linalg.norm(q[jq] - q[0]) - 1e-9
            k0 = int(np.argmax(keep))
            sides[0] = first[k0:]
    return np.concatenate(sides)


def circle(u, v, r, k=160):
    t = np.linspace(0, 2 * np.pi, k, endpoint=False)
    return np.stack([u + r * np.cos(t), v + r * np.sin(t)], 1)


def distance(P, poly, closed=True, reach=.5):
    """Signed distance of points to an outline: below 0 inside. Open lines give the plain distance."""
    P = np.asarray(P, float)
    q = np.concatenate([poly, poly[:1]]) if closed else poly
    l = np.linalg.norm(np.diff(q, axis=0), axis=1)
    n = np.maximum(1, np.ceil(l / .0006).astype(int))
    fine = np.concatenate([q[i] + (q[i + 1] - q[i]) * (np.arange(n[i]) / n[i])[:, None] for i in range(len(n))] + [q[-1:]])
    # Far points need no exact answer, only near ones do.
    m = np.full(len(P), reach)
    close = np.flatnonzero(((P > fine.min(0) - reach) & (P < fine.max(0) + reach)).all(1))
    m[close] = np.minimum(cKDTree(fine).query(P[close], distance_upper_bound=reach, workers=4)[0], reach)
    if not closed:
        return m
    lo, hi = poly.min(0), poly.max(0)
    box = np.flatnonzero(((P > lo) & (P < hi)).all(1))
    a, d = poly, np.roll(poly, -1, 0) - poly
    b = a + d
    for s in range(0, len(box), 20000):
        i = box[s:s + 20000]
        p = P[i]
        # Even or odd number of sides to the right; sides sorted out by height first.
        c = (a[:, 1] <= p[:, 1:]) != (b[:, 1] <= p[:, 1:])
        r, k = np.nonzero(c)
        x = a[k, 0] + (p[r, 1] - a[k, 1]) / d[k, 1] * d[k, 0]
        odd = np.bincount(r[p[r, 0] < x], minlength=len(i)) % 2 == 1
        m[i[odd]] *= -1
    return m


def cut(V, T, f, extra=(), snap=.06):
    """Splits triangles along f = 0 (f per point). Returns points, triangles, f, extras (per point), and per triangle the old one."""
    f = f.copy()
    V = V.copy()
    extra = [e.copy() for e in extra]
    E = np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]])
    E.sort(1)
    key = E[:, 0].astype(np.int64) * len(V) + E[:, 1]
    uk, inv = np.unique(key, return_inverse=True)
    a, b = uk // len(V), uk % len(V)
    fa, fb = f[a], f[b]
    cross = fa * fb < 0
    # Points almost on the line are moved onto it, so no slivers appear.
    t = np.where(cross, fa / np.where(cross, fa - fb, 1), .5)
    for end, near in ((a, cross & (t < snap)), (b, cross & (t > 1 - snap))):
        i = np.flatnonzero(near)
        w = t[i, None]
        p, q = a[i], b[i]
        V[end[i]] = V[p] * (1 - w) + V[q] * w
        for e in extra:
            ww = w if e.ndim > 1 else w[:, 0]
            e[end[i]] = e[p] * (1 - ww) + e[q] * ww
        f[end[i]] = 0
    fa, fb = f[a], f[b]
    cross = fa * fb < 0
    c = np.flatnonzero(cross)
    w = (fa[c] / (fa[c] - fb[c]))
    new = np.full(len(uk), -1)
    new[c] = len(V) + np.arange(len(c))
    V2 = np.concatenate([V, V[a[c]] * (1 - w)[:, None] + V[b[c]] * w[:, None]])
    ex2 = [np.concatenate([e, e[a[c]] * ((1 - w)[:, None] if e.ndim > 1 else 1 - w) + e[b[c]] * (w[:, None] if e.ndim > 1 else w)]) for e in extra]
    f2 = np.concatenate([f, np.zeros(len(c))])
    n = len(T)
    m = new[inv].reshape(3, n).T       # new point on edges 01, 12, 20
    k = (m >= 0).sum(1)
    out, src = [T[k == 0]], [np.flatnonzero(k == 0)]
    one = np.flatnonzero(k == 1)
    if len(one):
        e = m[one].argmax(1)
        r = T[one]
        i = np.arange(len(one))
        A, B, C, M = r[i, e], r[i, (e + 1) % 3], r[i, (e + 2) % 3], m[one].max(1)
        out += [np.stack([A, M, C], 1), np.stack([M, B, C], 1)]
        src += [one, one]
    two = np.flatnonzero(k == 2)
    if len(two):
        e = m[two].argmin(1)           # the edge without a cut: from B to C, A is alone
        r, mm = T[two], m[two]
        i = np.arange(len(two))
        B, C, A = r[i, e], r[i, (e + 1) % 3], r[i, (e + 2) % 3]
        CA, AB = mm[i, (e + 1) % 3], mm[i, (e + 2) % 3]
        out += [np.stack([A, AB, CA], 1), np.stack([AB, B, C], 1), np.stack([AB, C, CA], 1)]
        src += [two, two, two]
    T2 = np.concatenate(out)
    src = np.concatenate(src)
    ok = (T2[:, 0] != T2[:, 1]) & (T2[:, 1] != T2[:, 2]) & (T2[:, 2] != T2[:, 0])
    return V2, T2[ok], f2, ex2, src[ok]


def side(T, f):
    """Per triangle: True where f is above 0."""
    s = f[T]
    return np.where(np.abs(s).max(1) > 0, s[np.arange(len(T)), np.abs(s).argmax(1)] > 0, False)


def soft(d, a, b):
    """0 at a and below, 1 at b and above, smooth between."""
    t = np.clip((d - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)
