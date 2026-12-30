"""The last look over a car before it is packed: nothing hangs in the air, and the cabin is the maker's own, deep black where it is black."""
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

import light
from paint import Maker, corners, pixels
from trim import Rays, face

TRIM = np.array([.014, .014, .015])         # what a cabin shows where a look from the skin met the bodywork behind the trim


def in_the_air(car, V, T, reach=.03):
    """Triangles whose middle is nowhere near the maker's car: slivers that span from one part to another."""
    v, _, _, t, _ = car.soup("Body")
    rng = np.random.default_rng(3)
    a = np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1)
    i = rng.choice(len(t), 600000, p=a / a.sum())
    r = rng.random((len(i), 2)); f = r.sum(1) > 1; r[f] = 1 - r[f]
    tree = cKDTree(np.concatenate([v[np.unique(t)], v[t[i, 0]] + (v[t[i, 1]] - v[t[i, 0]]) * r[:, :1] + (v[t[i, 2]] - v[t[i, 0]]) * r[:, 1:]]))
    w = np.array([(1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4), (1, 1, 0), (1, 0, 1), (0, 1, 1)], float); w /= w.sum(1)[:, None]
    P = np.einsum("kc,tcx->tkx", w, V[T])
    d = tree.query(P.reshape(-1, 3), workers=2)[0].reshape(len(T), -1)
    return (d > reach).sum(1) >= 3


def cabin(car, part, colour, surface):
    """Works on the cabin's own piece of the sheet. Colours stay the maker's: only body paint that shines through, dark blots on light seats and
    a sky mirrored in the lining go, and the screens come straight from the maker's picture. Also gives where the screens are."""
    V, T, N, U = part
    size = len(colour)
    r = pixels(U, T, size)
    y, x = np.nonzero(r[..., 0] >= 0)
    i, w1, w2 = r[y, x, 0].astype(int), r[y, x, 1], r[y, x, 2]
    w = np.stack([1 - w1 - w2, w1, w2], 1)[..., None]
    P, n = (V[T[i]] * w).sum(1), (N[T[i]] * w).sum(1)
    c, a = colour[y, x, :3].copy(), (colour[y, x, 3] * 2 - 1).clip(0, 1)
    glow = surface[y, x, 2] > .3                # screens and lights keep their own
    c += TRIM * a[:, None]
    top = np.percentile(P[:, 1], 99.5)
    # Blots: dark spots in something light, where the maker's part lay a little deeper than the skin.
    lum = np.zeros((size, size)); lum[y, x] = c.mean(1)
    mask = np.zeros((size, size), bool); mask[y, x] = True
    y0, y1, x0, x1 = y.min(), y.max() + 1, x.min(), x.max() + 1
    L, M = lum[y0:y1, x0:x1], mask[y0:y1, x0:x1]
    fill = L.copy(); idx = ndimage.distance_transform_edt(~M, return_distances=False, return_indices=True); fill = fill[tuple(idx)]
    small = fill[::3, ::3]
    mid = ndimage.zoom(ndimage.percentile_filter(small, 62, size=17), 3, order=1)[:L.shape[0], :L.shape[1]]
    mid = np.pad(mid, ((0, L.shape[0] - mid.shape[0]), (0, L.shape[1] - mid.shape[1])), mode="edge")
    blot = M & (mid > .12) & (fill < mid * .42)
    blot = ndimage.binary_dilation(blot, iterations=3) & M
    good = M & ~blot
    j = ndimage.distance_transform_edt(~good, return_distances=False, return_indices=True)
    C = np.zeros((*L.shape, 3)); C[y - y0, x - x0] = c
    C = np.where(blot[..., None], C[tuple(j)], C)
    for k in range(3):                          # the patch melts into what is round it
        s = ndimage.gaussian_filter(np.where(M, C[..., k], 0), 4) / np.maximum(1e-3, ndimage.gaussian_filter(M.astype(float), 4))
        C[..., k] = np.where(blot, s, C[..., k])
    c = C[y - y0, x - x0]
    colour, surface = colour.copy(), surface.copy()
    colour[y, x, :3] = c
    colour[y, x, 3] = .5
    b = blot[y - y0, x - x0]
    screen = np.zeros((size, size), bool)
    flat = face(V, T)[0][i]
    # The dashboard, looked at straight from the seats: along the skin's own turning normals, vents and chrome edges came out smeared.
    q = car.soup("Body", keep={"Screens"}); q = q[0][q[3]].reshape(-1, 3); lo, hi = q.min(0), q.max(0)
    k = np.flatnonzero((np.abs(P[:, 0]) < .84) & (P[:, 1] < hi[1] + .04) & (P[:, 1] > lo[1] - .26) & (P[:, 2] > lo[2] - .22) & (flat[:, 2] < -.25))
    if len(k):
        whole, ahead = Maker(car, "Body", drop=light.PLATES | light.CLEAR), np.array([0, 0, 1.])
        solid = Rays(whole.v, whole.t)
        rng, col, met, smo, cnt = np.random.default_rng(5), 0., 0., 0., 0.
        for _ in range(12):
            m = whole.look(P[k] + np.concatenate([rng.uniform(-.0014, .0014, (len(k), 2)), np.full((len(k), 1), -.05)], 1), np.tile(ahead, (len(k), 1)), .12)
            ok = m["depth"] < 8
            col, met, smo, cnt = col + m["col"] * ok[:, None], met + m["metal"] * ok, smo + m["smooth"] * ok, cnt + ok
            if _ == 0:
                hit = P[k] + ahead * (np.minimum(m["depth"], .12) - .05)[:, None]
                open_ = corners(solid, hit, np.tile(-ahead, (len(k), 1)), 40, .06) * .92 + .08
        good = cnt > 8
        k, cnt, open_ = k[good], cnt[good], open_[good]
        colour[y[k], x[k], :3] = col[good] / cnt[:, None] * open_[:, None]
        surface[y[k], x[k]] = np.stack([0 * cnt, 0 * cnt, met[good] / cnt * .5 * np.minimum(1, open_ * 1.25), np.minimum(smo[good] / cnt, .5)], 1)
        b[k] = False
    # The screens, straight from the maker's: the skin lies a little before or behind them.
    maker = Maker(car, "Body", keep={"Screens"})
    lo, hi = maker.v[maker.t].min((0, 1)) - (.004, .004, .06), maker.v[maker.t].max((0, 1)) + (.004, .004, .06)
    d = -np.median(maker.n[np.unique(maker.t)], axis=0); d /= np.linalg.norm(d)
    k = np.flatnonzero(((P > lo) & (P < hi)).all(1) & ((flat * d).sum(1) < -.35))
    if len(k):
        m = maker.look(P[k] - d * .07, np.tile(d, (len(k), 1)), .14)
        k, col = k[m["depth"] < 8], m["col"][m["depth"] < 8]
        colour[y[k], x[k], :3] = np.maximum(col, .006)
        surface[y[k], x[k]] = 0, 0, .7, .3         # they shine a little with the lamps on
        b[k] = False
        screen[y[k], x[k]] = True
    surface[y[b], x[b], :2] = 0
    lining = (P[:, 1] > top - .16) & (n[:, 1] < -.2)
    surface[y[lining], x[lining], 3] = np.minimum(surface[y[lining], x[lining], 3], .08)
    # Satin, not mirrors: a strip that shows the sky whole reads as a hole in a black cabin.
    surface[y, x, 3] = np.minimum(surface[y, x, 3], np.where(surface[y, x, 2] > .3, .5, .32))
    return colour, surface, screen
