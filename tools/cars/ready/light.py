"""From the maker's car to our light one: outside (left half, mirrored in the game), inside, wheel, steering wheel, wipers."""
import numpy as np
from scipy import ndimage

from hull import backed, skin, spots
from trim import Rays, ball, drop_crumbs, face, grow, pack, seen, smooth
from lighten import lighten

PLATES = {"Plate", "Plate_Back"}
GEAR = {"Steel", "Bolt", "Cast", "Chassis", "Spring", "Damper", "Pad", "Caliper_Grey", "Caliper_Red", "Caliper_Yellow", "Caliper_Black", "Caliper", "Dark", "Exhaust"}
CLEAR = {"Glass", "Glass_Dark", "Lens", "Lens_Red", "Lens_Smoke", "Lens_Amber"}
INSIDE = ("Trim", "Skin", "Carpet", "Headliner", "Seat", "Wood", "Screen", "Speaker", "Belt", "Pedal", "Mirror_Case")
PAINT = ("Paint",)


def bright(m):
    """The wheel's own metal, whatever colour the maker gave it; Alloy_Dark is its shaded side."""
    return np.char.startswith(m.astype(str), "Alloy") & (m != "Alloy_Dark")


def is_inside(name):
    return name.startswith(INSIDE)


def real_normals(V, T, hv, hn, ht, rays, level=.94):
    """Points take the maker's own smooth direction where the skin lies on one of its panels."""
    N = smooth(V, T)
    i, d, a, b = rays.hit(V + N * .004, -N, .012)
    q = (hn[ht[i]] * np.stack([1 - a - b, a, b], 1)[..., None]).sum(1)
    q /= np.maximum(1e-9, np.linalg.norm(q, axis=1))[:, None]
    good = (i >= 0) & ((q * N).sum(1) > level) & (np.abs(d - .004) < .0015)
    N[good] = q[good]
    return N


def grille_plug(car, h=.004, wide=.05):
    """Points that close the front between grille bars, so that the bars become a picture with bumps."""
    names = [p["material"] for p in car.parts["Body"] if p["material"].startswith(("Mesh_", "Grille"))]
    if not names:
        return np.zeros((0, 3))
    v, _, _, t, m = car.soup("Body", drop=PLATES | {"Wiper"})
    mine = np.isin(m, names)
    out = []
    for s in (1, -1):
        c = v[t].mean(1)
        g = mine & (c[:, 2] * s > 1.6)
        if not g.any():
            continue
        q = v[t[g]].reshape(-1, 3)
        lo, hi = q.min(0)[:2] - .004, q.max(0)[:2] + .004
        lo[0] = -.02
        n = np.ceil((hi - lo) / h).astype(int) + 1
        gx, gy = np.meshgrid(lo[0] + np.arange(n[0]) * h, lo[1] + np.arange(n[1]) * h, indexing="ij")
        O = np.stack([gx.ravel(), gy.ravel(), np.full(gx.size, 4. * s)], 1)
        i, d, *_ = Rays(v, t).hit(O, np.tile([0, 0, -float(s)], (len(O), 1)))
        z = np.where(i >= 0, 4 - d, 0).reshape(gx.shape)
        k = int(round(wide / h))
        big = np.pad(z, k, mode="edge")
        closed = ndimage.grey_closing(big, (k, k))[k:-k, k:-k]
        lift = closed - z
        near = np.zeros(gx.shape, bool)
        near[tuple(np.round((q[:, :2] - lo) / h).astype(int).clip(0, n - 1).T)] = True
        near = ndimage.binary_dilation(near, iterations=4)
        from skimage.morphology import convex_hull_image
        l, k = ndimage.label(near)
        near = np.any([convex_hull_image(l == a + 1) for a in range(k)], 0)
        k = (lift > .002) & near & (z > 1.6)
        out.append(np.stack([gx[k], gy[k], s * (closed[k] - .0006)], 1))
    return np.concatenate(out)


def outside(car, triangles, far=400):
    v, n, _, t, m = car.soup("Body", drop=PLATES | {"Wiper"})
    lo, hi = v.min(0) - .09, v.max(0) + .09
    lo[0] = 0
    P = grille_plug(car)
    V, T = skin(v, t, lo, hi, extra=P)
    keep = seen(V, T, Rays(V, T)) & (face(V, T)[0][:, 1] > -.93)
    R = Rays(v, t)
    fn, _ = face(V, T)
    i, *_ = R.hit(V[T].mean(1) + fn * .004, -fn, .05)
    keep &= ~np.isin(np.where(i >= 0, m[i], "-"), list(GEAR))
    keep = grow(T, keep, len(V), 2)
    V, T, _ = pack(V, drop_crumbs(V, T[keep], .004))
    V[np.abs(V[:, 0]) < 1e-5, 0] = 0
    N = real_normals(V, T, v, n, t, R)
    mid = V[:, 0] == 0
    N[mid, 0] = 0
    N /= np.maximum(1e-9, np.linalg.norm(N, axis=1))[:, None]
    o, e = lighten(V, T, N, triangles, error=.05, weight=.006, even=False)
    f, _ = lighten(V, T, N, far, error=.3, weight=.004, prune=True, even=False)
    near, away = pack(V, o), pack(V, f)
    return near[0], near[1], N[near[2]], e, (away[0], away[1], N[away[2]], 0.)


def inside(car, triangles, head):
    """The cabin as one skin, full width; `head` is a point in the free air of the cabin."""
    v, n, _, t, m = car.soup("Body")
    lo, hi = np.array([-1., .12, -2.0]), np.array([1., max(1.5, v[:, 1].max() + .02), 1.15])       # a tall car's roof is higher
    V, T = skin(v, t, lo, hi, h=.008, r=.014, seed=head, fine=.004, extra=backed(v, n, t[~np.isin(m, ["Glass", "Glass_Dark"])], .024, .008))
    R = Rays(V, T)
    fn, _ = face(V, T)
    c = V[T].mean(1) + fn * .002
    # Seen from around the heads, or from outside through the glass.
    keep = np.zeros(len(T), bool)
    for p in np.array(head) + np.random.default_rng(1).uniform(-1, 1, (40, 3)) * (.45, .12, .55):
        d = p - c
        l = np.linalg.norm(d, axis=1)
        i = np.flatnonzero(~keep & ((fn * d).sum(1) > 0))
        h, *_ = R.hit(c[i], d[i] / l[i, None], 9)
        _, far, *_ = R.hit(c[i], d[i] / l[i, None], 9)
        keep[i[(h < 0) | (far > l[i])]] = True
    # And from outside through the windows: round the car, and from where the player's camera follows it.
    i, *_ = Rays(v, t).hit(V[T].mean(1) + fn * .004, -fn, .02)
    glass = np.isin(np.where(i >= 0, m[i], "-"), ["Glass", "Glass_Dark"])
    G = Rays(V, T[~glass])
    a = np.radians(np.arange(0, 360, 20))
    for q in np.concatenate([np.stack([np.sin(a) * d, np.full(len(a), y), np.cos(a) * d - .3], 1) for d, y in ((4.2, 1.5), (5.5, 2.4))] + [[(0, 2.2, -6.5), (.8, 1.9, -5), (-.8, 1.9, -5), (0, 1.5, -4)]]):
        d = q - c
        l = np.linalg.norm(d, axis=1)
        j = np.flatnonzero(~keep & ~glass & ((fn * d).sum(1) > 0))
        h, far, *_ = G.hit(c[j], d[j] / l[j, None], 9)
        keep[j[(h < 0) | (far > l[j])]] = True
    # With a door open, floor and the seats' sides show too.
    low = V[T].mean(1)
    keep |= (fn[:, 1] > .4) & (low[:, 1] < head[1] - .55)
    keep |= (np.abs(fn[:, 0]) > .4) & (np.abs(low[:, 0]) < .74) & (low[:, 1] < head[1] - .3) & (low[:, 2] > head[2] - .55)
    # The panes themselves are drawn from outside.
    keep = grow(T, keep, len(V), 1) & ~glass
    V, T, _ = pack(V, drop_crumbs(V, T[keep], .002))
    N = real_normals(V, T, v, n, t, Rays(v, t), .9)
    o, e = lighten(V, T, N, triangles, error=.08, weight=.012, prune=True, even=False)
    V, T, u = pack(V, o)
    return V, T, N[u], e


def spokes(car, triangles):
    """The front of the wheel between hub and rim, made light straight from the maker's own."""
    v, n, _, t, m = car.soup("Wheel_FL")
    far = np.hypot(v[:, 1], v[:, 2])
    al = np.isin(m, [k for k in np.unique(m) if k.startswith(("Alloy", "Cap", "Chrome", "Hub", "Paint"))])
    rim = far[t[bright(m)]].max()
    fn, _ = face(v, t)
    keep = al & (v[t].mean(1)[:, 0] > .0) & (far[t].max(1) < rim * .97) & seen(v, t, Rays(v, t), low=-2, rays=300) & (fn[:, 0] > -.3)
    c = v[t].mean(1)
    q = np.hypot(c[:, 1], c[:, 2])
    keep &= ~((q > rim * .8) & ((fn[:, 1] * c[:, 1] + fn[:, 2] * c[:, 2]) / np.maximum(q, 1e-6) < -.45))
    _, a, b = np.unique(np.round(v * 5e3).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    V, T = v[a], b.ravel()[t[keep]]
    T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
    N = smooth(V, T)
    o, e = lighten(V, T, N, triangles, error=.05, weight=.0008, prune=True, even=False)
    V, T, u = pack(V, o)
    return V, T, smooth(V, T), e


def tyre(car, around=28):
    """Tyre, rim edge and barrel turned from the maker's own outline, closed behind the spokes by one flat disc."""
    v, n, _, t, m = car.soup("Wheel_FL")
    r = np.hypot(v[:, 1], v[:, 2])
    rubber = np.unique(t[np.isin(m, [k for k in np.unique(m) if k.startswith(("Tyre", "Sidewall", "Tread"))])])
    metal = np.unique(t[bright(m)])
    R, rim = r[rubber].max(), r[metal].max()
    out = lambda q, s, w=.012: (v[rubber][np.abs(r[rubber] - q) < w, 0] * s).max() * s
    lip = v[metal][r[metal] > rim * .985, 0].max()
    disc = np.unique(t[np.isin(m, ["Disc"])])
    back = v[disc, 0].max() - .004 if len(disc) else 0.
    side = (rim + R) / 2 * .985
    line = [(out(side, -1), side), (out(R - .018, -1), R - .010), (out(R - .004, -1), R), (out(R - .004, 1), R), (out(R - .018, 1), R - .010), (out(side, 1), side),
            (out(rim + .006, 1), rim + .002), (lip, rim - .004), (lip - .012, rim - .022), (back, rim - .030)]
    P = np.array(line)
    d = np.diff(P, axis=0)
    fn = np.stack([-d[:, 1], d[:, 0]], 1) * -1
    fn = np.stack([d[:, 1], -d[:, 0]], 1) * -1
    fn /= np.linalg.norm(fn, axis=1)[:, None]
    V, N, T = [], [], []
    a = np.linspace(0, 2 * np.pi, around + 1)
    smooth_from = [0, 1, 2, 3, 4, 5]      # rubber is round, metal has edges
    for k in range(len(d)):
        i = len(V)
        for e in (0, 1):
            q = k + e
            nn = fn[k]
            if (q in (1, 2, 3, 4, 5)):
                nn = fn[q - 1] + fn[q]
                nn = nn / np.linalg.norm(nn)
            for x in a:
                V.append((P[q, 0], P[q, 1] * np.cos(x), P[q, 1] * np.sin(x)))
                N.append((nn[0], nn[1] * np.cos(x), nn[1] * np.sin(x)))
        for j in range(around):
            T += [(i + j, i + j + 1, i + around + 1 + j), (i + j + 1, i + around + 2 + j, i + around + 1 + j)]
    k = len(V)
    V.append((back, 0, 0)); N.append((1, 0, 0))
    for x in a:
        V.append((back, P[-1, 1] * np.cos(x), P[-1, 1] * np.sin(x))); N.append((1, 0, 0))
    T += [(k, k + 1 + j, k + 2 + j) for j in range(around)]
    V, N, T = np.array(V), np.array(N), np.array(T)
    f, _ = face(V, T)
    flip = (f * N[T].mean(1)).sum(1) < 0
    T[flip] = T[flip][:, ::-1]
    part = np.repeat(np.arange(len(d) + 1), [around * 2] * len(d) + [around])
    rubber = pack(V, T[part < 6])
    rim = pack(V, T[part >= 6])
    return (rubber[0], rubber[1], N[rubber[2]], 0.), (rim[0], rim[1], N[rim[2]], 0.)


def direct(car, node, keep, triangles, weight=.002, long=0):
    """Small loose parts, made light as they are."""
    v, n, u, t, m = car.soup(node, keep=keep)
    # Points at one place with one direction are one point.
    key = np.round(np.concatenate([v * 1e4, n * 20], 1)).astype(np.int64)
    _, a, b = np.unique(key, axis=0, return_index=True, return_inverse=True)
    V, N, T = v[a], n[a], b.ravel()[t]
    if long:
        from scipy.sparse import coo_matrix
        from scipy.sparse.csgraph import connected_components
        l = connected_components(coo_matrix((np.ones(len(T) * 2), (np.r_[T[:, 0], T[:, 1]], np.r_[T[:, 1], T[:, 2]])), (len(V), len(V))), False)[1]
        big = np.array([np.linalg.norm(np.ptp(V[l == k], axis=0)) > long for k in range(l.max() + 1)])
        T = T[big[l[T[:, 0]]]]
    o, e = lighten(V, T, N, triangles, error=.05, weight=weight, even=False)
    V, T, u = pack(V, o)
    return V, T, N[u], e


def cap(car, around=24):
    """The whole front of the wheel as one flat disc, for cars further away."""
    v, n, _, t, m = car.soup("Wheel_FL")
    r = np.hypot(v[:, 1], v[:, 2])
    metal = np.unique(t[bright(m)])
    rim = r[metal].max()
    x = v[metal][r[metal] > rim * .985, 0].max() - .003
    a = np.linspace(0, 2 * np.pi, around, endpoint=False)
    q = np.stack([np.full(around, x), (rim + .004) * np.cos(a), (rim + .004) * np.sin(a)], 1)
    V = np.concatenate([[(x, 0, 0)], q])
    T = np.array([(0, 1 + j, 1 + (j + 1) % around) for j in range(around)])
    if face(V, T)[0][0, 0] < 0:
        T = T[:, ::-1]
    return V, T, np.tile([1., 0, 0], (len(V), 1)), 0.


def head(car):
    """A point in the free air of the cabin, between the front seats' head rests."""
    v, _, _, t, m = car.soup("Body")
    seat = np.isin(m, [k for k in np.unique(m) if k.startswith("Seat")])
    q = v[np.unique(t[seat])]
    roof = v[np.unique(t[np.char.startswith(m.astype(str), "Headliner")])] if (np.char.startswith(m.astype(str), "Headliner")).any() else v
    front = q[q[:, 2] > np.median(q[:, 2])]
    return np.array([0, min(front[:, 1].max() - .16, roof[:, 1].max() - .22), np.median(front[:, 2]) - .05])
