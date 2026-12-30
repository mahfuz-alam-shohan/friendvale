"""Cuts the front doors out of the light car, so that they can open: skin, window and inside trim along the maker's own gap, and the edges
of door and frame between them. Doors turn round one upright line at their front edge (Car.shader, parts 6 and 7)."""
import numpy as np
import shapely
from scipy.spatial import cKDTree

from trim import Rays, drop_crumbs, face, pack

# The gap round the front left door seen from the left, in pixels of 4 mm from z = 1.6 (towards the tail) and y = 1.9 (down).
GAPS = {
    "executive_sedan": [(162, 408), (160, 370), (161, 330), (166, 290), (175, 262), (187, 238), (228, 228), (262, 208), (330, 175), (390, 141), (470, 131), (474, 220), (478, 408)],
    "sport_sedan": [(176, 411), (174, 370), (174, 330), (178, 295), (186, 270), (198, 247), (240, 232), (277, 214), (340, 180), (385, 155), (454, 146), (458, 226), (461, 411)],
    "hot_hatchback": [(185, 411), (184, 370), (184, 335), (187, 300), (194, 275), (203, 262), (222, 257), (228, 236), (262, 210), (330, 178), (392, 147), (458, 132), (458, 235), (460, 411)],
    "luxury_suv": [(161, 367), (160, 330), (160, 290), (163, 255), (172, 225), (180, 215), (215, 200), (250, 172), (330, 108), (395, 60), (443, 48), (444, 195), (445, 367)],
    "electric_fastback": [(161, 411), (159, 370), (159, 330), (161, 300), (167, 275), (178, 259), (203, 251), (212, 228), (245, 212), (300, 183), (365, 161), (440, 146), (442, 235), (445, 411)],
    "grand_tourer": [(205, 411), (203, 370), (203, 330), (205, 300), (212, 285), (222, 270), (245, 262), (262, 238), (305, 214), (355, 188), (405, 170), (480, 168), (549, 181), (553, 239), (568, 243), (563, 300), (556, 360), (554, 411)]}


def outline(name):
    p = np.array(GAPS[name], float)
    return np.stack([1.6 - p[:, 0] * .004, 1.9 - p[:, 1] * .004], 1)      # z, y


def cut(V, T, A, glass, poly, side, inner):
    """Splits triangles along the outline. A: everything else a point carries. Returns points, triangles, A, glass and which triangles belong to the door."""
    P = poly if isinstance(poly, shapely.Geometry) else shapely.Polygon(poly)
    shapely.prepare(P)
    c = V[T].mean(1)
    n, _ = face(V, T)
    n[:, 0] *= side
    x = V[T][:, :, 0] * side
    may = (x.max(1) > .52) & (n[:, 0] < -.12 if inner else n[:, 0] > .02) & (x.min(1) > (.58 if inner else .40))
    zy = V[:, [2, 1]]
    out_v, out_a, out_t, out_g, out_d = [V], [A], [T[~may]], [glass[~may]], [np.zeros((~may).sum(), bool)]
    k = len(V)
    for i in np.flatnonzero(may):
        t = T[i]
        q = zy[t]
        tri = shapely.Polygon(q)
        if tri.area < 1e-9 or not P.intersects(tri):
            out_t.append(t[None]); out_g.append(glass[i:i + 1]); out_d.append(np.zeros(1, bool)); continue
        if P.contains(tri):
            out_t.append(t[None]); out_g.append(glass[i:i + 1]); out_d.append(np.ones(1, bool)); continue
        M = np.linalg.inv(np.stack([q[1] - q[0], q[2] - q[0]], 1))
        up = np.cross(np.append(q[1] - q[0], 0), np.append(q[2] - q[0], 0))[2] > 0
        for piece, door in ((tri.intersection(P), True), (tri.difference(P), False)):
            for g in getattr(shapely.constrained_delaunay_triangles(piece), "geoms", []) if piece.area > 1e-8 else []:
                r = np.array(g.exterior.coords)[:3]
                if (np.cross(np.append(r[1] - r[0], 0), np.append(r[2] - r[0], 0))[2] > 0) != up:
                    r = r[::-1]
                b = (r - q[0]) @ M.T
                w = np.stack([1 - b.sum(1), b[:, 0], b[:, 1]], 1)
                out_v.append(w @ V[t]); out_a.append(w @ A[t])
                out_t.append(np.array([[k, k + 1, k + 2]])); k += 3
                out_g.append(glass[i:i + 1]); out_d.append(np.array([door]))
    return np.concatenate(out_v), np.concatenate(out_t), np.concatenate(out_a), np.concatenate(out_g), np.concatenate(out_d)


def weld(V, T, A, part):
    """Points at one place with the same everything are one point again."""
    key = np.round(np.concatenate([V * 2e4, A * 2e3, part[:, None] * 1e3], 1)).astype(np.int64)
    _, a, b = np.unique(key, axis=0, return_index=True, return_inverse=True)
    T = b.ravel()[T]
    ok = (T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])
    return a, T, ok


def edges(poly, outer, inner, side, dash):
    """The strip between skin and trim along the outline: for the door's edge (looks away from the door) and the frame (looks into the opening)."""
    p = []
    m = len(poly)
    for i in range(m):
        a, b = poly[i], poly[(i + 1) % m]
        n = max(1, int(np.ceil(np.linalg.norm(b - a) / .22)))
        p += [a + (b - a) * j / n for j in range(n)]
    p = np.array(p)
    mid = p.mean(0)
    q = mid + (p - mid) * .996
    o = np.stack([np.full(len(p), 2. * side), q[:, 1], q[:, 0]], 1)
    i, d, *_ = outer.hit(o, np.tile([-float(side), 0, 0], (len(p), 1)))
    xo = np.where((i >= 0) & (d < 1.6), 2 - d, np.nan)
    o[:, 0] = .3 * side
    i, d, *_ = inner.hit(o, np.tile([float(side), 0, 0], (len(p), 1)))
    xi = np.where((i >= 0) & (d < .75), .3 + d, np.nan)
    # A ray that slips over the door's corner meets the windscreen far inside: such a point goes by others at its height.
    f = np.where(np.isnan(xo), -9, xo)
    apart = np.abs(p[:, 1][:, None] - p[:, 1][None])
    level = np.where(apart < .15, f[None] - apart, -9).max(1)
    slipped = ~np.isnan(xo) & (xo < level - .05)
    xo[slipped] = level[slipped]
    for x in (xo, xi):
        bad = np.isnan(x)
        x[bad] = np.interp(np.flatnonzero(bad), np.flatnonzero(~bad), x[~bad], period=len(x))
    # Thin round the window, thicker below it.
    deep = np.where(p[:, 1] > np.median(p[:, 1]), .04, .15)
    xi = np.clip(xi, xo - deep, xo - .004)
    xi = np.where(p[:, 0] > dash, xo - .05, xi)
    e = np.roll(p, -1, 0) - p
    area = np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1])
    nz, ny = (e[:, 1], -e[:, 0]) if area > 0 else (-e[:, 1], e[:, 0])
    l = np.hypot(nz, ny)
    N = np.stack([np.zeros(len(p)), ny / l, nz / l], 1)
    V, M, T = [], [], []
    for a in range(len(p)):
        b = (a + 1) % len(p)
        k = len(V)
        V += [(xo[a] * side, p[a, 1], p[a, 0]), (xi[a] * side, p[a, 1], p[a, 0]), (xi[b] * side, p[b, 1], p[b, 0]), (xo[b] * side, p[b, 1], p[b, 0])]
        M += [N[a]] * 4
        T += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    V, M, T = np.array(V), np.array(M), np.array(T)
    f, _ = face(V, T)
    wrong = (f * M[T].mean(1)).sum(1) < 0
    T[wrong] = T[wrong][:, ::-1]
    # Round the window it is the rubber seal, below it paint.
    return V, T, M, np.repeat(p[:, 1] > np.percentile(p[:, 1], 45), 4)


def spot(m, T, colour, paint, tone=.012):
    """A place on the sheet with nothing but paint, or nothing but black trim."""
    size = len(colour)
    q = np.unique(T)
    U = m["U"][q]
    y, x = ((1 - U[:, 1]) * size).astype(int).clip(4, size - 5), (U[:, 0] * size).astype(int).clip(4, size - 5)
    a = np.stack([colour[y + i, x + j] for i in (-4, 0, 4) for j in (-4, 0, 4)])
    good = a[..., 3].min(0) if paint else -np.abs(a[..., 3] - .5).max(0) - np.abs(a[..., :3] - tone).max((0, 2)) * 4
    return U[np.argmax(good)]


def open_up(car, name, m, colour):
    """Gives a finished version of a car (pack.build, still in the maker's directions) doors that turn."""
    poly = outline(name)
    V, T, G, C = m["V"], m["T"], m["G"], m["C"]
    A = np.concatenate([m["N"], m["U"], m["X"], C], 1)
    kind = m["kind"][T[:, 0]]             # 0 the rest, 1 outside, 2 inside
    mv, _, _, mt, mm = car.soup("Body", keep={"Mirror"})
    glass_mid = mv[mv[:, 0] > .5].mean(0)
    # In front of the dashboard there is no trim: the hinge pillar of the body and the bare inside of the door are made here.
    dash = car.at["Steering_Wheel"][2, 3] + .06
    whole = shapely.Polygon(poly)
    behind, before = whole.intersection(shapely.box(-9, -9, dash, 9)), shapely.box(dash, -9, 9, 9)
    # Round the window the trim stays with the car: only what lies below the glass is the door's own inside.
    pane = V[T[G & (kind == 1)]]
    c = pane.mean(1)
    belt = pane[np.array([whole.contains(shapely.Point(q[2], q[1])) for q in c]) & (np.abs(c[:, 0]) > .5)][..., 1].min() - .015
    behind = behind.intersection(shapely.box(-9, -9, 9, belt))
    painted, black = spot(m, T[kind == 1], colour, True), spot(m, T[kind == 2], colour, False)
    trim = spot(m, T[kind == 2], colour, False, .016)
    groups = [(V, T[kind == 0], A, G[kind == 0], np.zeros((kind == 0).sum(), int))]
    extra = []

    def plain(n, uv):
        t = np.cross(n, [0, 1., .01])
        t /= np.maximum(1e-9, np.linalg.norm(t, axis=1))[:, None]
        return np.concatenate([n, np.broadcast_to(uv, (len(n), 2)), t, np.ones((len(n), 1)), np.zeros((len(n), 4))], 1)
    for side, part in ((1, 6), (-1, 7)):
        mine = V[T].mean(1)[:, 0] * side > 0
        o, i = (kind == 1) & mine, (kind == 2) & mine
        rays = Rays(V, T[o]), Rays(V, T[i])
        skin = np.median(np.abs(V[T[o]].mean(1)[:, 0])[shapely.contains_xy(whole, *V[T[o]].mean(1)[:, [2, 1]].T) & (V[T[o]].mean(1)[:, 1] < belt)])
        # The outside mirror stands before the skin; the door's edge must not reach for it.
        c = V[T[o]].mean(1) * [side, 1, 1]
        bare = Rays(V, T[o][~((np.linalg.norm(c - glass_mid, axis=1) < .34) & (c[:, 0] > np.interp(c[:, 1], [.9, 1.2], [.92, .80])))])
        for sel, shape, inner in ((o, whole, False), (i, behind, True)):
            v, t, a, g, d = cut(V, T[sel], A, G[sel], shape, side, inner)
            if not inner:
                v2, t2, a2, g2, d2 = cut(v, t[d], a, g[d], before, side, False)
                t2 = t2[d2 & ~g2]           # no black copy of a pane that reaches past the dashboard
                n2 = a2[:, :3]
                push = np.array([side, 0, 0])
                extra.append((v2 - push * .05, t2, plain(n2, trim), np.zeros(len(t2), bool), np.zeros(len(t2), int)))
                extra.append((v2 - push * .035, t2[:, ::-1], plain(-n2, trim), np.zeros(len(t2), bool), np.full(len(t2), part)))
                # The outside mirror hangs on the door.
                c = v[t].mean(1) * [side, 1, 1]
                body = np.interp(c[:, 1], [.9, 1.2], [.90, .80])
                # Handles and strips face every way.
                d |= shapely.contains_xy(whole.buffer(-.012), c[:, 2], c[:, 1]) & (c[:, 0] > np.interp(c[:, 1], [belt, 1.5], [skin - .1, skin - .42]))
                d |= (np.linalg.norm(c - glass_mid, axis=1) < .30) & (c[:, 0] > body)
            else:             # loose bits go: they would hang in the opening
                # Handles, switches and the backs of the trim face every way and belong to the door too.
                c = v[t].mean(1)
                d |= shapely.contains_xy(behind.buffer(-.01), c[:, 2], c[:, 1]) & (np.abs(v[t][..., 0]).min(1) > skin - .2)
                k = np.flatnonzero(d)
                _, one = np.unique(np.round(v * 2e3).astype(np.int64), axis=0, return_inverse=True)
                stay = drop_crumbs(v, one.ravel()[t[k]], .03, whole=True)
                keep = np.ones(len(t), bool)
                keep[k[~stay]] = False
                # Crumbs of trim in the window's opening go too; whole pieces, like a pillar's cover, stay.
                c = v[t].mean(1)
                hole = whole.buffer(-.02).intersection(shapely.box(-9, belt, dash, 9))
                up = np.flatnonzero(shapely.contains_xy(hole, c[:, 2], c[:, 1]) & (c[:, 0] * side > skin - .3) & ~d)
                if len(up):
                    keep[up] = drop_crumbs(v, one.ravel()[t[up]], .06, whole=True)
                t, g, d = t[keep], g[keep], d[keep]
            groups.append((v, t, a, g, np.where(d, part, 0)))
        ev, et, en, seal = edges(poly, bare, rays[1], side, dash)
        uv = np.where(seal[:, None], black, painted)
        extra.append((ev, et, plain(en, uv), np.zeros(len(et), bool), np.full(len(et), part)))
        extra.append((ev, et[:, ::-1], plain(-en, uv), np.zeros(len(et), bool), np.zeros(len(et), int)))
    Vs, Ts, As, Gs, Ps, k = [], [], [], [], [], 0
    for v, t, a, g, p in groups + extra:
        # A point belongs to one part only.
        for part in np.unique(p):
            v2, t2, u = pack(v, t[p == part])
            Vs.append(v2); Ts.append(t2 + k); As.append(a[u]); Gs.append(g[p == part]); Ps.append(np.full(len(v2), part)); k += len(v2)
    V, T, A, G, P = np.concatenate(Vs), np.concatenate(Ts), np.concatenate(As), np.concatenate(Gs), np.concatenate(Ps)
    a, T, ok = weld(V, T, A, P)
    V, A, P, T, G = V[a], A[a], P[a], T[ok], G[ok]
    N = A[:, :3] / np.maximum(1e-9, np.linalg.norm(A[:, :3], axis=1))[:, None]
    C = A[:, 9:13].copy()
    C[:, 0] += np.where(P > 0, P, 0)
    X = A[:, 5:9].copy()
    X[:, :3] /= np.maximum(1e-9, np.linalg.norm(X[:, :3], axis=1))[:, None]
    X[:, 3] = np.where(X[:, 3] < 0, -1, 1)
    return dict(V=V, T=T, G=G, N=N, U=A[:, 3:5], X=X, C=C)


def hinge(name, levels_v):
    """Where the door turns: a little inside the skin at its front edge."""
    p = outline(name)
    z = p[:, 0].max()
    near = levels_v[(np.abs(levels_v[:, 2] - z) < .12) & (np.abs(levels_v[:, 1] - .6) < .2)]
    return near[:, 0].max() - .055, z - .035
