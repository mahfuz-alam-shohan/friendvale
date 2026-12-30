"""The last look over a car before it is packed: nothing hangs in the air, and the cabin is clean and readable."""
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

import light
from paint import Maker, pixels
from trim import face

TRIM = np.array([.050, .049, .047])         # what a cabin shows where the maker let bare paint or nothing be seen
ROOF = np.array([.46, .445, .42])            # cloth under the roof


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
    """Works on the cabin's own piece of the sheet: no body paint, no black, a light roof lining, screens that show their picture, no dark blots on the seats."""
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
    # Under the roof: one soft cloth.
    top = np.percentile(P[:, 1], 99.5)
    under = (n[:, 1] < -.45) & (P[:, 1] > top - .22) & (np.abs(P[:, 0]) < .62) & ~glow
    lamp = (n[:, 1] < -.45) & (P[:, 1] > top - .22) & (np.abs(P[:, 0]) < .62) & glow       # reading lamps and their frames: cloth too
    c[lamp] = c[under].mean(0) if under.any() else ROOF
    glow &= ~lamp
    under |= lamp
    c[under] = ROOF * (.55 + .45 * np.minimum(1, c[under].mean(1, keepdims=True) / max(1e-6, np.median(c[under].mean(1)) * 1.4 if under.any() else 1)))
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
    # Black plastic is dark grey in life, and a cabin has light of its own.
    l = c.mean(1, keepdims=True)
    k = np.sqrt(l ** 2 + (TRIM.mean() * 1.15) ** 2)
    c = np.where(glow[:, None], c, c * np.minimum(k / np.maximum(l, 1e-4), 1.6) + TRIM / TRIM.mean() * np.maximum(0, k - 1.6 * l))
    # Windows let less light in here than in life, so dark cloth and plastic are drawn a good step lighter, light leather hardly.
    c = np.where(glow[:, None], c, c * (1 + .6 * np.exp(-c.mean(1, keepdims=True) / .12)))
    colour, surface = colour.copy(), surface.copy()
    colour[y, x, :3] = c
    colour[y, x, 3] = .5
    b = blot[y - y0, x - x0]
    # The screens, straight from the maker's: the skin lies a little before or behind them.
    flat = face(V, T)[0][i]
    maker = Maker(car, "Body", keep={"Screens"})
    lo, hi = maker.v[maker.t].min((0, 1)) - (.004, .004, .06), maker.v[maker.t].max((0, 1)) + (.004, .004, .06)
    d = -np.median(maker.n[np.unique(maker.t)], axis=0); d /= np.linalg.norm(d)
    k = np.flatnonzero(((P > lo) & (P < hi)).all(1) & ((flat * d).sum(1) < -.35))
    if len(k):
        m = maker.look(P[k] - d * .07, np.tile(d, (len(k), 1)), .14)
        k, col = k[m["depth"] < 8], m["col"][m["depth"] < 8]
        colour[y[k], x[k], :3] = np.maximum(col * 1.3, .006)
        surface[y[k], x[k]] = 0, 0, 0, .3
        b[k] = False
        shown = np.zeros(len(y), bool); shown[k] = True
        lamp &= ~shown
    surface[y[b], x[b], :2] = 0
    surface[y[lamp], x[lamp]] = 0, 0, 0, .08
    lining = (P[:, 1] > top - .16) & (n[:, 1] < -.2)
    surface[y[lining], x[lining], 3] = np.minimum(surface[y[lining], x[lining], 3], .08)
    # Satin, not mirrors: a screen or a bright strip that shows the sky whole reads as a hole in the cabin.
    surface[y, x, 3] = np.minimum(surface[y, x, 3], np.where(surface[y, x, 2] > .3, .5, .32))
    return colour, surface, int(b.sum())
