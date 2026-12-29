"""Simple solid pieces: rings, tubes, cushions, boxes. Every piece is (V, T, N, UV) with UV inside one swatch (0..1)."""
import numpy as np


def smooth(V, T, angle=40):
    """Points doubled where faces meet at more than the angle; soft normals elsewhere. Returns V, T, N and the old point of each."""
    V = np.asarray(V, float)
    T = np.asarray(T, int)
    fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    ok = np.linalg.norm(fn, axis=1) > 1e-12
    T, fn = T[ok], fn[ok]
    unit = fn / np.linalg.norm(fn, axis=1)[:, None]
    key = np.round(V, 5)
    _, same = np.unique(key, axis=0, return_inverse=True)
    same = same.ravel()
    corners = {}
    for t in range(len(T)):
        for q in T[t]:
            corners.setdefault(same[q], []).append(t)
    lim = np.cos(np.radians(angle))
    nv, nn, src, made, T2 = [], [], [], {}, []
    for t in range(len(T)):
        tri = []
        for q in T[t]:
            near = [f for f in corners[same[q]] if unit[f] @ unit[t] > lim]
            n = fn[near].sum(0)
            n /= max(1e-12, np.linalg.norm(n))
            k = (q, *np.round(n, 3))
            if k not in made:
                made[k] = len(nv)
                nv.append(V[q]); nn.append(n); src.append(q)
            tri.append(made[k])
        T2.append(tri)
    return np.array(nv), np.array(T2), np.array(nn), np.array(src)


def grid(P, close_u=False, close_v=False):
    """Triangles of a grid of points P[u][v]."""
    nu, nv = P.shape[:2]
    T = []
    for i in range(nu if close_u else nu - 1):
        for j in range(nv if close_v else nv - 1):
            a, b, c, d = i * nv + j, (i + 1) % nu * nv + j, (i + 1) % nu * nv + (j + 1) % nv, i * nv + (j + 1) % nv
            T += [(a, b, c), (a, c, d)]
    return P.reshape(-1, 3), np.array(T)


def piece(V, T, angle=40, scale=1.):
    """Finished piece; UV laid flat along the main direction of each face, in metres times scale."""
    V, T, N, _ = smooth(V, T, angle)
    a = np.abs(N).argmax(1)
    uv = np.where((a == 0)[:, None], V[:, [1, 2]], np.where((a == 1)[:, None], V[:, [0, 2]], V[:, [0, 1]])) * scale
    return V, T, N, uv


def join(*parts):
    out = [[], [], [], []]
    n = 0
    for V, T, N, uv in parts:
        out[0].append(V); out[1].append(np.asarray(T) + n); out[2].append(N); out[3].append(uv)
        n += len(V)
    return tuple(np.concatenate(o) for o in out)


def move(p, at=(0, 0, 0), turn=None):
    V, T, N, uv = p
    if turn is not None:
        V, N = V @ turn.T, N @ turn.T
    return V + np.array(at), T, N, uv


def turn(axis, deg):
    a = np.radians(deg)
    c, s = np.cos(a), np.sin(a)
    return {"x": np.array([[1, 0, 0], [0, c, -s], [0, s, c]]), "y": np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]), "z": np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])}[axis]


def lathe(profile, seg, start=0., angle=40, sweep=2 * np.pi):
    """Turned round the y axis: profile of (radius, y)."""
    full = abs(sweep - 2 * np.pi) < 1e-6
    a = start + np.linspace(0, sweep, seg if full else seg + 1, endpoint=not full)
    P = np.array([[(r * np.cos(t), y, r * np.sin(t)) for r, y in profile] for t in a])
    V, T = grid(P, close_u=full)
    return piece(V, T, angle)


def pillow(size, r=.03, n=2, angle=70):
    """A box with rounded edges, centred."""
    s = np.array(size, float) / 2
    r = min(r, *(s * .98))
    V, T = [], []
    k = [-1.] + [(-1 + 2 * i / n) * .0 for i in range(0)] + [1.]
    # each face: a grid with the rounding on its rim
    t = np.concatenate([[-1.], np.linspace(-1, 1, 2), [1.]])
    for ax in range(3):
        for sg in (1, -1):
            u, v = (ax + 1) % 3, (ax + 2) % 3
            rows = [(-1, -1), (-1, 0), (1, 0), (1, 1)] if n == 1 else [(-1, -1), (-1, -.45), (-1, 0), (1, 0), (1, .45), (1, 1)]
            P = np.zeros((len(rows), len(rows), 3))
            for i, (a, e) in enumerate(rows):
                for j, (b, f) in enumerate(rows):
                    d = np.zeros(3)
                    d[ax], d[u], d[v] = sg, e, f
                    d /= np.linalg.norm(d)
                    c = np.zeros(3)
                    c[ax], c[u], c[v] = sg * (s[ax] - r), a * (s[u] - r), b * (s[v] - r)
                    P[i, j] = c + d * r
            q, w = grid(P)
            if sg < 0:
                w = w[:, ::-1]
            T.append(w + len(V) * len(P) ** 2)
            V.append(q)
    return piece(np.concatenate(V), np.concatenate(T), angle)


def sweep(profile, ys, shape=None, angle=50, caps=True):
    """A closed outline in x, z (counter-clockwise seen from +y ... ) carried along y; shape(x, z, y) may bend it."""
    P = np.array([[(x, y, z) for x, z in profile] for y in ys], float)
    if shape:
        for i in range(P.shape[0]):
            for j in range(P.shape[1]):
                P[i, j] = shape(*P[i, j])
    V, T = grid(P, close_v=True)
    n = len(profile)
    area = sum(profile[i][0] * profile[(i + 1) % n][1] - profile[(i + 1) % n][0] * profile[i][1] for i in range(n))
    if area < 0:
        T = T[:, ::-1]
    if caps:
        extra = []
        for s, flip in ((0, area < 0), (len(ys) - 1, area > 0)):
            c = len(V)
            V = np.concatenate([V, P[s].mean(0)[None]])
            for j in range(n):
                a, b = s * n + j, s * n + (j + 1) % n
                extra.append((c, b, a) if flip else (c, a, b))
        T = np.concatenate([T, np.array(extra)])
    return piece(V, T, angle)


def tube(path, r, seg=6, angle=80, close=False):
    path = np.array(path, float)
    n = len(path)
    P = np.zeros((n, seg, 3))
    for i in range(n):
        d = path[(i + 1) % n if close else min(i + 1, n - 1)] - path[(i - 1) % n if close else max(i - 1, 0)]
        d /= np.linalg.norm(d)
        u = np.cross(d, [0, 0, 1.]) if abs(d[2]) < .95 else np.cross(d, [0, 1., 0])
        u /= np.linalg.norm(u)
        w = np.cross(u, d)
        for j in range(seg):
            a = 2 * np.pi * j / seg
            P[i, j] = path[i] + (u * np.cos(a) + w * np.sin(a)) * (r if np.isscalar(r) else r[i])
    V, T = grid(P, close_u=close, close_v=True)
    return piece(V, T, angle)
