"""Cuts ready-made people into heads, tops and bottoms that fit each other, with lighter versions, and writes them for the game.
usage: python3 parts.py <repo>            everything
"""
import sys, os, glob, json, struct, numpy as np, cv2
from multiprocessing import Pool
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from PIL import Image
import source, cast, skeleton as sk
cv2.setNumThreads(1)
from skeleton import unity, AXES, INDEX

RING = {"m": 1.548, "f": 1.487}          # height of the cut through the neck
SIZE = 1024
LODS = [None, (0.42, 0.004), (0.15, 0.011), (0.05, 0.03)]   # share of triangles aimed at, most error allowed (metres)

def sex(name): return "f" if "Female" in name else "m"
def tex(q, kind, what):
    im = _tex(q, kind, what); return im if im is None or im.shape[0] == 2 * SIZE else cv2.resize(im, (2 * SIZE, 2 * SIZE), interpolation=cv2.INTER_LINEAR)
def _tex(q, kind, what):
    f = glob.glob(q["dir"] + f"/Textures/*_{kind}_{what}.tga")
    return np.array(Image.open(f[0]).convert("RGBA" if kind == "opacity" else "RGB")) if f else None
def small(im, size=SIZE): return cv2.resize(im, (size, size), interpolation=cv2.INTER_AREA)
def lin(c): return (np.asarray(c, float) / 255) ** 2.2

# ---------- a person as split vertices ----------
class Mesh:
    """Triangles over vertices that each have one place, normal and texture spot."""
    def __init__(s, P, N, UV, W, T, **extra):
        s.P, s.N, s.UV, s.W, s.T = P, N, UV, W, T
        s.x = extra                                 # per-vertex extras (ao, skin, slice ...)
    def take(s, tri):
        T = s.T[tri]; u, inv = np.unique(T, return_inverse=True)
        return Mesh(s.P[u], s.N[u], s.UV[u], s.W[u], inv.reshape(-1, 3), **{k: v[u] for k, v in s.x.items()})
    @staticmethod
    def join(ms):
        o = 0; T = []
        for m in ms: T.append(m.T + o); o += len(m.P)
        c = lambda f: np.concatenate([f(m) for m in ms])
        return Mesh(c(lambda m: m.P), c(lambda m: m.N), c(lambda m: m.UV), c(lambda m: m.W), np.concatenate(T), **{k: c(lambda m: m.x[k]) for k in ms[0].x})

def person(name):
    q = source.load(name)
    V = unity(q["V"]); W = np.zeros((len(V), len(sk.BONES)))
    for i, w in enumerate(q["W"]):
        for b, k in w: W[i, sk.fold(b)] += k
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    key = np.c_[q["T"].reshape(-1), np.round(q["UV"].reshape(-1, 2) * 8192), np.round(q["N"].reshape(-1, 3) * 40), np.repeat(q["tm"], 3)]
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    v = q["T"].reshape(-1)[first]
    m = Mesh(V[v], unity(q["N"].reshape(-1, 3)[first]), q["UV"].reshape(-1, 2)[first].astype(float), W[v], inv.reshape(-1, 3))
    m.x["src"] = v
    mats = np.array(q["mats"])[q["tm"]]
    m.x["ao"] = shade(q, V)[v]
    return q, m, mats, V

def shade(q, V):
    """How much open sky each spot sees in the rest pose, 0..1 (cached)."""
    f = f"{cast.WORK}/ao_{q['name']}.npy"
    if os.path.exists(f): return np.load(f)
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    solid = np.array(q["mats"])[q["tm"]] != "opacity"
    bvh = BVHTree.FromPolygons([Vector(p) for p in V], [tuple(int(k) for k in t) for t in q["T"][solid]])
    N = np.zeros_like(V); np.add.at(N, q["T"].reshape(-1), unity(q["N"].reshape(-1, 3))); N /= np.maximum(1e-9, np.linalg.norm(N, axis=1, keepdims=True))
    k = np.arange(40) + .5; ph = np.pi * (1 + 5 ** .5) * k; y = 1 - 2 * k / 40; D = np.stack([np.cos(ph) * np.sqrt(1 - y * y), y, np.sin(ph) * np.sqrt(1 - y * y)], 1)
    out = np.ones(len(V))
    for i in range(len(V)):
        d = D[D @ N[i] > .1]; c = d @ N[i]; o = Vector(V[i] + N[i] * .004); s = 0.
        for r, w in zip(d, c):
            h = bvh.ray_cast(o, Vector(r), .45)
            s += w * (1 if h[0] is None else min(1, h[3] / .45) ** .7)
        if len(c): out[i] = s / c.sum()
    os.makedirs(cast.WORK, exist_ok=True); out = .25 + .75 * out; np.save(f, out); return out

def islands(m, tri):
    """Texture islands of these triangles: a number for each."""
    n, l = connected_components(coo_matrix((np.ones(2 * len(tri)), (np.r_[m.T[tri, 0], m.T[tri, 1]], np.r_[m.T[tri, 1], m.T[tri, 2]])), shape=(len(m.P),) * 2), directed=False)
    # the split by normals can cut an island: join corners that share a texture spot and a place
    key = np.c_[m.x["src"], np.round(m.UV * 4096)]; _, g = np.unique(key, axis=0, return_inverse=True)
    e = coo_matrix((np.ones(len(g)), (l, g + n)), shape=(n + g.max() + 1,) * 2)
    _, c = connected_components(e, directed=False)
    lab = c[l[m.T[tri, 0]]]; _, lab = np.unique(lab, return_inverse=True); return lab

def cut(m, tri, height, above):
    """Keeps the part of the triangles above (or below) a height, with new vertices along the cut."""
    m = m.take(tri); side = m.P[:, 1] >= height if above else m.P[:, 1] < height
    keep = side[m.T].all(1); mixed = side[m.T].any(1) & ~keep
    new = {}; add = {k: [] for k in ("P", "N", "UV", "W", *m.x)}; T = [m.T[keep]]; n0 = len(m.P)
    def mid(a, b):
        k = (min(a, b), max(a, b))
        if k not in new:
            a, b = k; t = (height - m.P[a, 1]) / (m.P[b, 1] - m.P[a, 1]); new[k] = n0 + len(new); f = lambda A: A[a] * (1 - t) + A[b] * t
            for n, A in (("P", m.P), ("N", m.N), ("UV", m.UV), ("W", m.W)): add[n].append(f(A))
            for n, A in m.x.items(): add[n].append(f(A) if A.dtype.kind == "f" else A[a])
        return new[k]
    more = []
    for t in m.T[mixed]:
        s = side[t]
        if s.sum() == 1:
            i = int(np.argmax(s)); a, b, c = t[i], t[(i + 1) % 3], t[(i + 2) % 3]; more.append((a, mid(a, b), mid(a, c)))
        else:
            i = int(np.argmin(s)); a, b, c = t[i], t[(i + 1) % 3], t[(i + 2) % 3]; p, r = mid(a, b), mid(a, c); more += [(p, b, c), (p, c, r)]
    if new:
        g = lambda A, n: np.concatenate([A, np.array(add[n], dtype=A.dtype)])
        out = Mesh(g(m.P, "P"), g(m.N, "N"), g(m.UV, "UV"), g(m.W, "W"), np.concatenate([m.T[keep], np.array(more, int).reshape(-1, 3)]), **{k: g(v, k) for k, v in m.x.items()})
    else: out = m
    return out.take(np.arange(len(out.T)))

# ---------- things every person of one sex shares ----------
_shared = {}
def main_skin(m, tri, UV_at=(0.5, 0.62)):
    lab = islands(m, tri); return tri[lab == np.argmax(np.bincount(lab, weights=[tri_area(m.UV, m.T[t]) for t in tri]))]
def tri_area(U, t):
    a, b, c = U[t]; return abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) / 2

def shared(g):
    """The one neck ring, and the one set of weights round the neck and hips, for all men or all women."""
    if g in _shared: return _shared[g]
    f = f"{cast.WORK}/shared_{g}.npz"
    if os.path.exists(f): _shared[g] = dict(np.load(f)); return _shared[g]
    names = cast.RING_FROM[g]
    R = []; an = np.linspace(-np.pi, np.pi, 33)
    for n in dict.fromkeys(names):
        q, m, mats, V = person(n); skin = main_skin(m, np.where(mats == "head")[0])
        r = cut(m, skin, RING[g], True); on = np.abs(r.P[:, 1] - RING[g]) < 1e-6; p = r.P[on]
        c = np.array([0, CENTRE[g]]); a = np.arctan2(p[:, 0], p[:, 2] - c[1]); d = np.hypot(p[:, 0], p[:, 2] - c[1]); o = np.argsort(a)
        gap = np.max(np.diff(np.r_[a[o], a[o][0] + 2 * np.pi]))
        if gap < .9: R.append(np.interp(an, np.r_[a[o] - 2 * np.pi, a[o], a[o] + 2 * np.pi], np.r_[d[o], d[o], d[o]]))
        print("  ring", n, len(p), "gap", round(float(gap), 2), "width", d.min().round(3), d.max().round(3))
    r = np.median(R, 0); r = (r + r[::-1]) / 2
    q, m, mats, V = person(REF[g]); body = np.unique(m.T[np.isin(mats, ["body", "head"])])
    s = dict(an=an, r=r, P=m.P[body], W=m.W[body]); np.savez(f, **s); _shared[g] = s; return s
CENTRE = {"m": -0.005, "f": -0.045}      # middle of the neck at the ring, forward
NECK = {"m": "Male_Adult_12", "f": "Female_Adult_17"}
REF = {"m": "Male_Adult_08", "f": "Female_Adult_08"}

def ring_fit(m, g, above):
    """Moves the skin next to the cut onto the shared ring, so any head meets any neck."""
    s = shared(g); c = CENTRE[g]; y = m.P[:, 1] - RING[g]; on = np.abs(y) < 1e-6
    a = np.arctan2(m.P[:, 0], m.P[:, 2] - c); d = np.hypot(m.P[:, 0], m.P[:, 2] - c)
    if not on.any(): return
    o = np.argsort(a[on]); ao, do = a[on][o], d[on][o]
    mine = np.interp(a, np.r_[ao - 2 * np.pi, ao, ao + 2 * np.pi], np.r_[do, do, do]); want = np.interp(a, s["an"], s["r"])
    k = np.clip(1 - np.abs(y) / (.035 if above else .02), 0, 1); k = k * k * (3 - 2 * k)
    f = 1 + k * (want / mine - 1); near = np.abs(y) < .035
    m.P[near, 0] *= f[near]; m.P[near, 2] = c + (m.P[near, 2] - c) * f[near]
    # one normal along the ring, from the ring itself
    e = 1e-3; q = lambda t: np.stack([np.sin(t) * np.interp(t, s["an"], s["r"]), np.cos(t) * np.interp(t, s["an"], s["r"])], -1)
    tg = q(np.clip(a + e, -np.pi, np.pi)) - q(np.clip(a - e, -np.pi, np.pi)); nn = np.stack([tg[:, 1], np.zeros(len(a)), -tg[:, 0]], -1); nn = nn / np.maximum(1e-9, np.linalg.norm(nn, axis=1, keepdims=True))
    nn *= np.sign((nn[:, 0] * np.sin(a) + nn[:, 2] * np.cos(a)))[:, None]
    m.N = m.N * (1 - k[:, None]) + nn * k[:, None]; m.N /= np.linalg.norm(m.N, axis=1, keepdims=True)

def same_weights(m, g, share):
    """Blends in the shared weights (share 0..1 per vertex), so layers that lie on each other move as one."""
    s = shared(g); i = share > 0
    if not i.any(): return
    d, n = cKDTree(s["P"]).query(m.P[i], k=6); w = 1 / (d + .004) ** 2; w /= w.sum(1, keepdims=True)
    W = (s["W"][n] * w[..., None]).sum(1); k = share[i][:, None]; m.W[i] = m.W[i] * (1 - k) + W * k
def ramp(x, a, b): return np.clip((x - a) / (b - a), 0, 1)

# ---------- colour ----------
def skin_mask(rgb, tone):
    """1 where a picture shows skin of this tone."""
    a = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB).astype(float); t = cv2.cvtColor(np.uint8([[tone]]), cv2.COLOR_RGB2LAB)[0, 0].astype(float)
    d = np.sqrt(((a[..., 1:] - t[1:]) ** 2).sum(-1) + ((a[..., 0] - t[0]) * .22) ** 2)
    return cv2.GaussianBlur(np.clip((19 - d) / 7, 0, 1).astype(np.float32), (0, 0), 2)
def at(img, UV):
    h, w = img.shape[:2]; x = np.clip(UV[:, 0] * w - .5, 0, w - 1).astype(np.float32); y = np.clip((1 - UV[:, 1]) * h - .5, 0, h - 1).astype(np.float32)
    return np.concatenate([cv2.remap(img, x[i:i + 30000, None], y[i:i + 30000, None], cv2.INTER_LINEAR).reshape(-1, *img.shape[2:]) for i in range(0, len(x), 30000)])
def cover(UVtris, size, grow=0):
    im = np.zeros((size, size), np.uint8)
    for t in UVtris: cv2.fillConvexPoly(im, np.round(np.c_[t[:, 0] * size, (1 - t[:, 1]) * size]).astype(np.int32), 255)
    return cv2.dilate(im, np.ones((3, 3), np.uint8), iterations=grow) if grow else im
def fill_out(rgb, known):
    """Spreads the known colours outward into the unknown, softly."""
    h = rgb.shape[0]; n = 256; k = cv2.resize((known > 0).astype(np.float32), (n, n), interpolation=cv2.INTER_AREA)
    a = cv2.resize(rgb.astype(np.float32) * (known > 0)[..., None], (n, n), interpolation=cv2.INTER_AREA); far = np.zeros_like(a); done = np.zeros((n, n), np.float32)
    for s in (1, 3, 9, 27, 60):
        c, w = cv2.GaussianBlur(a, (0, 0), s), cv2.GaussianBlur(k, (0, 0), s); t = np.clip(w * 60, 0, 1) * (1 - done); far += c / np.maximum(w, 1e-6)[..., None] * t[..., None]; done += t
    far += (rgb[known > 0].mean(0) if (known > 0).any() else 128) * (1 - done)[..., None]
    soft = np.clip(cv2.GaussianBlur((known > 0).astype(np.float32), (0, 0), 2) * 2 - 1, 0, 1)[..., None]
    return np.clip(rgb * soft + cv2.resize(far, (h, h), interpolation=cv2.INTER_CUBIC) * (1 - soft), 0, 255).astype(np.uint8)
def plain(rgb):
    """Skin with no necklace and no collar shadow painted on it; the pores stay."""
    k = rgb.shape[0] // 20 | 1; soft = np.dstack([cv2.medianBlur(rgb[..., i].copy(), k) for i in range(3)]); fine = rgb.astype(np.float32) - cv2.GaussianBlur(rgb.astype(np.float32), (0, 0), 3)
    return np.clip(cv2.GaussianBlur(soft, (0, 0), k / 6) + np.where(np.abs(fine).max(-1, keepdims=True) < 5, fine, 0), 0, 255)
def meet(rgb, base, edge):
    """Shifts the colours of base so that they meet those of rgb at the edge; the shift dies out with the distance."""
    h = rgb.shape[0]; n = 512; e = cv2.resize(edge.astype(np.float32), (n, n), interpolation=cv2.INTER_AREA); d = cv2.resize((rgb.astype(np.float32) - base.astype(np.float32)) * edge[..., None], (n, n), interpolation=cv2.INTER_AREA)
    out = np.zeros_like(d); done = np.zeros((n, n), np.float32)
    for s in (2, 5, 12, 30, 75):
        c, w = cv2.GaussianBlur(d, (0, 0), s), cv2.GaussianBlur(e, (0, 0), s); t = np.clip(w * 25, 0, 1) * (1 - done); out += c / np.maximum(w, 1e-6)[..., None] * t[..., None]; done += t
    out *= np.exp(-cv2.distanceTransform((e < .5).astype(np.uint8), cv2.DIST_L2, 5) / (n * .09))[..., None]
    return np.clip(base + cv2.resize(cv2.GaussianBlur(out, (0, 0), 2), (h, h), interpolation=cv2.INTER_CUBIC), 0, 255)
def surface(q, kind):
    """Bump in red and green, shine in blue."""
    n = tex(q, kind, "normal"); s = tex(q, kind, "specular")
    n = np.full((SIZE, SIZE, 3), (128, 128, 255), np.uint8) if n is None else small(n)
    s = np.full((SIZE, SIZE), 40, np.uint8) if s is None else small(s).max(-1)
    return np.dstack([n[..., 0], n[..., 1], s])

# ---------- lighter versions and files ----------
def tangents(m):
    P, U = m.P[m.T], m.UV[m.T]; e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; d1, d2 = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]
    r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)
    t = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / r[:, None]; b = (e2 * d1[:, :1] - e1 * d2[:, :1]) / r[:, None]; ar = np.linalg.norm(np.cross(e1, e2), axis=1)[:, None]
    f = lambda v: v / np.maximum(1e-9, np.linalg.norm(v, axis=1, keepdims=True)) * ar
    Tn, Bn = np.zeros_like(m.P), np.zeros_like(m.P)
    for j in range(3): np.add.at(Tn, m.T[:, j], f(t)); np.add.at(Bn, m.T[:, j], f(b))
    Tn -= m.N * (Tn * m.N).sum(1, keepdims=True); Tn /= np.maximum(1e-9, np.linalg.norm(Tn, axis=1, keepdims=True))
    return np.c_[Tn, np.where((np.cross(m.N, Tn) * Bn).sum(1) < 0, -1., 1.)]
def lighter(m, share, most, lock):
    if len(m.T) < 8: return m, 0.
    import ctypes as ct, meshoptimizer.simplifier as mo
    f, z, fp, up = mo.lib.meshopt_simplifyWithAttributes, ct.c_size_t, ct.POINTER(ct.c_float), ct.POINTER(ct.c_uint)
    f.argtypes = [up, up, z, fp, z, z, fp, z, fp, z, ct.POINTER(ct.c_ubyte), z, ct.c_float, ct.c_uint, fp]; f.restype = z
    I = m.T.astype(np.uint32).reshape(-1).copy(); D = np.zeros_like(I); P = np.ascontiguousarray(m.P, np.float32); A = np.ascontiguousarray(np.c_[m.N, m.UV], np.float32); w = np.array([.25, .25, .25, .5, .5], np.float32)
    lk = lock.astype(np.uint8); e = ct.c_float(0); ptr = lambda a, t: a.ctypes.data_as(t)
    n = f(ptr(D, up), ptr(I, up), len(I), ptr(P, fp), len(P), 12, ptr(A, fp), 20, ptr(w, fp), 5, ptr(lk, ct.POINTER(ct.c_ubyte)), max(12, int(len(I) * share) // 3 * 3), most, 4, ct.byref(e))   # 4: errors in metres
    e = [e.value]
    o = Mesh(m.P, m.N, m.UV, m.W, D[:n].reshape(-1, 3).astype(int), **m.x); return o.take(np.arange(len(o.T))), float(e[0])
def write(path, lods):
    out = [struct.pack("<4sI", b"FVP1", len(lods))]
    for m, err, most_bones in lods:
        W = m.W.copy(); k = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, k, 1); w[:, most_bones:] = 0; w /= w.sum(1, keepdims=True)
        b = np.floor(w * 255).astype(int); b[:, 0] += 255 - b.sum(1)
        t = tangents(m); s8 = lambda v: np.clip(np.round(v * 127), -127, 127).astype(np.int8); u8 = lambda v: np.clip(np.round(v * 255), 0, 255).astype(np.uint8)
        out += [struct.pack("<IIf", len(m.P), m.T.size, err), np.clip(np.round(m.P * 16000), -32767, 32767).astype("<i2").tobytes(), s8(m.N).tobytes(), s8(t).tobytes(),
                np.round(np.clip(m.UV, 0, 1) * 65535).astype("<u2").tobytes(), np.c_[m.x["slice"].astype(np.uint8), u8(m.x["skin"]), u8(m.x["ao"])].astype(np.uint8).tobytes(),
                k.astype(np.uint8).tobytes(), b.astype(np.uint8).tobytes(), m.T.astype("<u2").tobytes()]
    open(path, "wb").write(b"".join(out))
def versions(solid, cards, ring_y=None):
    """The fine mesh and three lighter ones. Hair cards thin out with distance: lashes go first, then all."""
    lods = []
    lock = np.zeros(len(solid.P), bool) if ring_y is None else np.abs(solid.P[:, 1] - ring_y) < .0006
    for i, l in enumerate(LODS):
        m, e = (solid, 0.) if l is None else lighter(solid, *l, lock)
        if cards is not None and i < 3:
            c = cards if i == 0 else cards.take(np.where(cards.x["big"][cards.T[:, 0]] > .5)[0])
            if len(c.T): m = Mesh.join([m, c])
        lods.append((m, e, [4, 3, 2, 1][i]))
    return lods
def save(im, path):
    os.makedirs(os.path.dirname(path), exist_ok=True); im = Image.fromarray(im)
    if path.endswith(".jpg"): im.save(path, quality=93, subsampling=0, optimize=True)
    else: im.save(path, optimize=True)

# ---------- the three kinds of part ----------
def chest_uv(g):
    """Every bit of head sheet that some top shows below the ring."""
    f = f"{cast.WORK}/chest_{g}.npy"
    if os.path.exists(f): return np.load(f)
    a = []
    for n in dict.fromkeys(cast.TOPS[g].values()):
        if n == "Female_Adult_06": continue
        q, m, mats, V = person(n); c = cut(m, main_skin(m, np.where(mats == "head")[0]), RING[g], False); a.append(c.UV[c.T])
    for x0, y0, x1, y1 in ((.34, .02, .70, .32), (.27, .15, .34, .32)):       # where the skin in a deep neckline is taken from: see chest()
        a.append(np.array([[[x0, y0], [x1, y0], [x1, y1]], [[x0, y0], [x1, y1], [x0, y1]]]))
    a = np.concatenate(a); np.save(f, a); return a

def reach(m, g):
    """Some people's own neck ends a few millimetres above the cut at the back. That open edge is drawn down to it."""
    w = np.unique(np.round(m.P, 4), axis=0, return_inverse=True)[1].reshape(-1); T = w[m.T]; e = np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1); u, k = np.unique(e, axis=0, return_counts=True)
    i = np.isin(w, u[k == 1]) & (m.P[:, 1] < RING[g] + .013); m.P[i, 1] = RING[g]
def mirrored(n, own, centre):
    """Paints the lent piece at the back of the neck with the person's own skin beside the hole, seen as in a mirror, so nothing shows where it starts."""
    from scipy.interpolate import LinearNDInterpolator, NearestNDInterpolator
    turn = lambda P: np.arctan2(P[:, 0], -(P[:, 2] - centre)); out = []; side = n.P[n.T].mean(1)[:, 0] > 0
    for k in (1, -1):
        if not (side == (k > 0)).any(): continue
        p = n.take(np.where(side == (k > 0))[0]); o = turn(own.P) * k; near = (o > -.05) & (o < 1.7) & (own.P[:, 1] < p.P[:, 1].max() + .05); O = np.c_[o[near] * .06, own.P[near, 1]]; V = np.c_[own.UV[near], own.x["ao"][near]]
        a = np.maximum(turn(p.P) * k, 0); edge = np.array([o[near][np.abs(own.P[near, 1] - y) < .012].min(initial=1.2) for y in p.P[:, 1]]); edge = np.where(edge > 1.1, np.median(edge), edge); edge = np.array([edge[np.abs(p.P[:, 1] - y) < .03].max() for y in p.P[:, 1]]); edge = np.array([edge[np.abs(p.P[:, 1] - y) < .03].mean() for y in p.P[:, 1]])
        at_ = np.c_[np.where(a < edge, 2 * edge - a, a) * .06, p.P[:, 1]]; v = LinearNDInterpolator(O, V)(at_); miss = np.isnan(v[:, 0]); v[miss] = NearestNDInterpolator(O, V)(at_[miss]) if miss.any() else v[miss]
        p.UV = v[:, :2]; p.x["ao"] = v[:, 2]; out.append(p)
    return Mesh.join(out)
def even_light(m, g):
    """Heads and tops come from different people: at the ring between them both get the same soft shade."""
    t = 1 - ramp(np.abs(m.P[:, 1] - RING[g]), .004, .06); m.x["ao"] = m.x["ao"] * (1 - t) + .9 * t
def make_head(args):
    g, hid, name, out = args; q, m, mats, V = person(name); tri = np.where(mats == "head")[0]; S = 2 * SIZE
    skin = main_skin(m, tri); lab = islands(m, tri); own = set(skin.tolist()); wrapped = name == "Female_Adult_06"
    col = tex(q, "head", "color"); srf = surface(q, "head"); hair = tex(q, "opacity", "color")
    chest = cover(chest_uv(g), S, 14); rest_tri = []; moved = []; uv = m.UV
    for c in range(lab.max() + 1):
        t = tri[lab == c]
        if t[0] in own: continue
        U = m.UV[m.T[t]]; P = m.P[m.T[t]]
        if U[..., 0].max() < .24 and U[..., 1].max() < .43 and np.abs(P[..., 0]).max() < .05 and P[..., 1].min() > RING[g]: continue   # inside of the mouth
        eye = U[..., 0].min() > .15 and U[..., 0].max() < .38 and U[..., 1].max() < .17
        if not wrapped and not eye and P[..., 1].mean() < RING[g] - .02 and np.abs(P[..., 0]).max() < .09 and P[..., 2].min() > -.02: continue                      # necklace
        (moved if not wrapped and not eye and (cover(U, S) & chest).any() else rest_tri).append(t)
    parts = []; up = skin if wrapped else None
    if wrapped: s = m.take(skin)
    else: s = cut(m, skin, RING[g], True); reach(s, g); ring_fit(s, g, True)
    same_weights(s, g, np.zeros(len(s.P)) if wrapped else 1 - ramp(np.abs(s.P[:, 1] - RING[g]), .01, .05)); s.x["slice"] = np.zeros(len(s.P)); parts.append(s)
    if not wrapped:
        even_light(s, g)
        # heads that came with a high collar have no skin low at the back: lend them some, just under the surface
        rq, rm, rmats, _ = person(NECK[g]); n = cut(rm, main_skin(rm, np.where(rmats == "head")[0]), RING[g], True); ring_fit(n, g, True)
        a = lambda P: np.arctan2(P[:, 0], P[:, 2] - CENTRE[g]); on = np.abs(cut(m, skin, RING[g], True).P[:, 1] - RING[g]) < 1e-6; mine = np.sort(a(cut(m, skin, RING[g], True).P[on]))
        cen = a(n.P[n.T].mean(1)); own_t = m.P[m.T[skin]]; w = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6.; own_t = np.einsum('kc,tcd->tkd', w, own_t); ot_a = a(own_t.reshape(-1, 3)).reshape(own_t.shape[:2]); bins = np.full(48, 9.)
        for f in range(own_t.shape[1]): np.minimum.at(bins, ((ot_a[:, f] + np.pi) / (2 * np.pi) * 48).astype(int) % 48, own_t[:, f, 1])
        bins = np.maximum(bins, np.maximum(np.roll(bins, 1), np.roll(bins, -1))); start = bins[((cen + np.pi) / (2 * np.pi) * 48).astype(int) % 48]
        miss = start > RING[g]; hole = (miss & (n.P[n.T][..., 1].max(1) < np.minimum(start + .006, RING[g] + .09))).sum() > 20; wide = np.max([np.roll(bins, k) for k in (-2, -1, 0, 1, 2)], 0); start = wide[((cen + np.pi) / (2 * np.pi) * 48).astype(int) % 48]; miss = start > RING[g]; low = n.P[n.T][..., 1].max(1) < np.minimum(start + .006, RING[g] + .09)
        if np.max(np.diff(np.r_[mine, mine[0] + 2 * np.pi])) > .9 and hole:
            n = n.take(np.where(low & miss)[0]); n.P -= n.N * (.0025 * ramp(n.P[:, 1], RING[g], RING[g] + .01))[:, None]
            same_weights(n, g, np.ones(len(n.P))); n.x["slice"] = np.zeros(len(n.P)); n = mirrored(n, cut(m, skin, RING[g], True), CENTRE[g]); even_light(n, g); parts.append(n); print("  neck lent to", name, len(n.T))
    if rest_tri:
        r = m.take(np.concatenate(rest_tri)); r.x["slice"] = np.zeros(len(r.P)); e = (r.UV[:, 0] > .15) & (r.UV[:, 0] < .38) & (r.UV[:, 1] < .17); r.x["ao"] = np.where(e, r.x["ao"] * .62, r.x["ao"]); parts.append(r)
    # skin tone of the neck, and a chest for heads whose own sheet has none
    lent = col.copy(); known = cover(m.UV[m.T[skin]], S, 3); far = known.copy()
    if not wrapped:
        low = known.copy(); low[:int(S * .5)] = 0; f = fill_out(col, low); z = (known == 0); z[:int(S * .44)] = False
        for t in rest_tri: z &= cover(m.UV[m.T[t]], S, 4) == 0
        col = np.where(z[..., None], f, col)
        # hair painted low on the back of the neck would show as stains under another top
        tn = np.median(at(col, s.UV[(s.P[:, 1] < RING[g] + .02) & (s.P[:, 2] > CENTRE[g] + .035)]), 0); r0, r1 = int(S * .515), int(S * .72); ok = skin_mask(col, tn); side = np.abs(np.arange(S) / S - .5) > .24; ok = np.where(side[None] & (cv2.GaussianBlur(col, (0, 0), 6).mean(-1) < .8 * tn.mean()), 0, ok); band = np.zeros((S, S), bool); band[r0:r1] = True
        for t in rest_tri: band &= cover(m.UV[m.T[t]], S, 4) == 0
        good = (ok > .6) & band; f = fill_out(col, good.astype(np.uint8)); mx = (cv2.GaussianBlur((band & (ok < .6)).astype(np.float32), (0, 0), 5) * np.clip((np.arange(S) - r0) / 60, 0, 1)[:, None] * 1.6).clip(0, 1)[..., None].astype(np.float32); mx *= band[..., None]; col = (col * (1 - mx) + f * mx).astype(np.uint8)
    raw = neck_tone(name); lift = np.ones(3); face = hand_tone(name)[1]
    if not wrapped and raw[0] < .55 * face[0]:
        lift = .72 * face / raw; up_ = np.clip((np.arange(S) / S - .43) / .08, 0, 1)[:, None] * np.ones((1, S))
        for t in rest_tri: up_[cover(m.UV[m.T[t]], S, 4) > 0] = 0
        up_ = cv2.GaussianBlur(up_, (0, 0), 4)[..., None]; col = np.clip((lin(col) * (1 + (lift - 1) * up_ * up_ * (3 - 2 * up_))) ** (1 / 2.2) * 255, 0, 255).astype(np.uint8); print("  neck lifted", name, lift.round(2))
    own_cover = cover(m.UV[m.T[np.concatenate([skin] + rest_tri)]], S, 3); sk_uv = s.UV[(s.P[:, 1] < RING[g] + .03) & (s.P[:, 1] > RING[g] - .01)]
    tone = np.median(at(col, sk_uv if len(sk_uv) else s.UV), 0)
    if not wrapped:
        rn = {"m": "Male_Adult_08", "f": "Female_Adult_17"}[g]; rq = source.load(rn); _, rm, rmats, _ = person(rn)
        full = {"m": "Sports_Male_01", "f": "Female_Adult_17"}[g]; fq = source.load(full); _, fm, fmats, _ = person(full); ft = main_skin(fm, np.where(fmats == "head")[0]); fc = tex(fq, "head", "color"); fcov = cover(fm.UV[fm.T[ft]], S, 2)
        fb = cut(fm, ft, RING[g], False); band = fb.UV[fb.P[:, 1] > RING[g] - .02]; ref = np.median(at(fc, band), 0)
        k = (raw * lift / np.maximum(neck_tone(full), 1e-4)) ** (1 / 2.2); base = np.clip(fill_out(fc, fcov) * k, 0, 255).astype(np.uint8)
        # below the neck a person's own skin carries the shade of the collar they were pictured in
        if name != full:
            under = cut(m, skin, RING[g] - .02, False); over = cover(m.UV[m.T[np.concatenate([own_t2 for own_t2 in rest_tri])]], S, 3) if rest_tri else np.zeros((S, S), np.uint8)
            gone = (cover(under.UV[under.T], S, 3) > 0) & (over == 0); own_cover = np.where(gone, 0, own_cover).astype(np.uint8)
        # soft edge between the person's own skin and the added chest
        lower = np.zeros((S, S), np.uint8); lower[int(S * (1 - (.47 if g == "m" else .45))):] = 255
        mask = cv2.GaussianBlur(cv2.erode(own_cover, np.ones((3, 3), np.uint8), iterations=8).astype(np.float32) / 255, (0, 0), 7)
        need = (lower > 0) & ((chest > 0) | (own_cover == 0)); mix = np.where(need, np.clip(mask * 2 - 1, 0, 1) if True else 1, 1)[..., None]
        keep_eye = np.zeros((S, S), bool); keep_eye[int(S * .58):, :int(S * .385)] = own_cover[int(S * .58):, :int(S * .385)] > 0
        blk = np.zeros((S, S), bool); blk[int(S * .6):, :int(S * .40)] = True
        inside = blk & (chest == 0); mix[inside] = 1
        for t in rest_tri: mix[cover(m.UV[m.T[t]], S, 4) > 0] = 1
        # the added chest starts in the very colour the person's own skin ends in, and comes to its own colour bit by bit
        own_edge = (mix[..., 0] > .97) & (own_cover > 0) & ~blk; own_edge[:int(S * .44)] = False; own_edge &= skin_mask(col, tone) > .5
        for t in rest_tri: own_edge &= cover(m.UV[m.T[t]], S, 4) == 0
        base = meet(col, plain(base), own_edge)
        col = np.clip(col * mix + base * (1 - mix), 0, 255).astype(np.uint8)
        flat = small((mix[..., 0] * 255).astype(np.uint8))[..., None] / 255.; shine = np.median(at(srf, sk_uv if len(sk_uv) else s.UV), 0)[2]; srf = np.clip(srf * flat + np.array([128, 128, shine]) * (1 - flat), 0, 255).astype(np.uint8)
    # hair cards: one side only, and pieces of the head sheet that lay where the chest goes
    cards = None; sheet = None
    ot = np.where(mats == "opacity")[0]
    if len(ot):
        seen = set(); k = []
        for t in ot:
            key = tuple(sorted(map(tuple, np.round(m.P[m.T[t]], 5))))
            if key not in seen: seen.add(key); k.append(t)
        c = m.take(np.array(k)); c.x["slice"] = np.full(len(c.P), 3.); l = islands(c, np.arange(len(c.T))); big = np.zeros(len(c.P))
        for i in range(l.max() + 1):
            v = np.unique(c.T[l == i]); lash = np.ptp(c.P[v, 1]) < .03 and c.P[v, 2].mean() > .03 and np.abs(c.P[v, 0]).max() < .07; big[v] = 0 if lash else 1
        c.x["big"] = big; cards = c
    hair = np.zeros((S, S, 4), np.uint8) if hair is None else cv2.resize(hair, (S, S), interpolation=cv2.INTER_AREA)
    used = cover(m.UV[m.T[ot]], S, 6) if len(ot) else np.zeros((S, S), np.uint8)
    for t in moved:
        U = m.UV[m.T[t]]; x0, x1, y0, y1 = [int(v) for v in (U[..., 0].min() * S, U[..., 0].max() * S + 1, (1 - U[..., 1].max()) * S, (1 - U[..., 1].min()) * S + 1)]
        w, h = x1 - x0 + 16, y1 - y0 + 16; free = cv2.integral((used > 0).astype(np.uint8)); ok = None
        for f in (1., .75, .5, .35):
            a, b = int(w * f), int(h * f)
            if a >= S or b >= S: continue
            z = free[b:, a:] - free[:-b, a:] - free[b:, :-a] + free[:-b, :-a]; p = np.argwhere(z[::8, ::8] == 0)
            if len(p): ok = (p[0][1] * 8, p[0][0] * 8, a, b, f); break
        assert ok, f"no room for a piece of {name}'s hair"
        X, Y, a, b, f = ok; pad = np.zeros((h, w, 3), np.uint8); sx0, sy0 = max(0, x0 - 8), max(0, y0 - 8); piece = q_piece(tex(q, "head", "color"), x0 - 8, y0 - 8, w, h)
        hair[Y:Y + b, X:X + a, :3] = cv2.resize(piece, (a, b), interpolation=cv2.INTER_AREA); hair[Y:Y + b, X:X + a, 3] = 255; used[Y:Y + b, X:X + a] = 255
        r = m.take(t); r.UV = np.c_[(X + (r.UV[:, 0] * S - x0 + 8) * f) / S, 1 - (Y + ((1 - r.UV[:, 1]) * S - y0 + 8) * f) / S]; r.x["slice"] = np.full(len(r.P), 3.); parts.append(r)
    solid = Mesh.join([Mesh(p.P, p.N, p.UV, p.W, p.T, **{k: p.x[k] for k in ("ao", "slice")}) for p in parts])
    sm = skin_mask(small(col), np.median(at(col, s.UV[(s.P[:, 2] > .05) & (s.P[:, 1] < RING[g] + .1)]), 0)); solid.x["skin"] = np.where(solid.x["slice"] < 1, at(sm, solid.UV), 0.)
    if cards is not None: cards = Mesh(cards.P, cards.N, cards.UV, cards.W, cards.T, ao=np.clip(cards.x["ao"] * .5 + .45, 0, 1), slice=cards.x["slice"], skin=np.zeros(len(cards.P)), big=cards.x["big"]); solid.x["big"] = np.ones(len(solid.P))
    lods = versions(solid, cards, None if wrapped else RING[g]); write(f"{out}/Models/{hid}.bytes", lods)
    save(small(col), f"{out}/Sheets/{hid}_color.jpg"); save(srf, f"{out}/Sheets/{hid}_surface.jpg")
    has_hair = (lods[0][0].x["slice"] > 2).any()
    if has_hair:
        # colour runs on under the clear parts, so strands have no dark rims
        rgb = fill_out(hair[..., :3], (hair[..., 3] > 100).astype(np.uint8)); keep = hair[..., 3:] > 100; rgb = np.where(keep, hair[..., :3], rgb); im = np.dstack([rgb, hair[..., 3]]); save(small(im), f"{out}/Sheets/{hid}_hair.png")
    print(hid, name, [(len(l[0].T), round(l[1] * 1000, 1)) for l in lods], "hair" if has_hair else "")
    return dict(id=hid, sex=g, source=name, hair=bool(has_hair), tone=hand_tone(name)[0].round(4).tolist(), errors=[round(l[1], 4) for l in lods], triangles=[len(l[0].T) for l in lods], goesWith=[])
def q_piece(im, x, y, w, h):
    p = cv2.copyMakeBorder(im, 32, 32, 32, 32, cv2.BORDER_REPLICATE); return p[y + 32:y + 32 + h, x + 32:x + 32 + w]

def neck_tone(name):
    """Colour (linear) of a person's own neck, in front. Their hands were painted to go with it."""
    g = sex(name); q, m, mats, V = person(name); s = cut(m, main_skin(m, np.where(mats == "head")[0]), RING[g] - .02, True); wrapped = name == "Female_Adult_06"
    if wrapped: i = (np.abs(s.P[:, 1] - 1.6) < .02) & (np.abs(np.abs(s.P[:, 0]) - .043) < .013) & (s.P[:, 2] > .02)
    else: i = (s.P[:, 1] < RING[g] + .03) & (s.P[:, 2] > CENTRE[g] + .035)
    return lin(np.median(at(tex(q, "head", "color"), s.UV[i]), 0))
def hand_tone(name):
    """What to divide a person's hands by. Hands go with the face, which is what one sees beside them; the neck alone is often painted in shade."""
    g = sex(name); q, m, mats, V = person(name); t = m.T[main_skin(m, np.where(mats == "head")[0])]; w = np.array([(i, j, 6 - i - j) for i in range(7) for j in range(7 - i)]) / 6.
    P, U = (np.einsum("kc,tcd->tkd", w, a[t]).reshape(-1, a.shape[1]) for a in (m.P, m.UV)); x = np.abs(P[:, 0]); y = P[:, 1] - RING[g]
    face = np.median(lin(at(tex(q, "head", "color"), U[(P[:, 2] > .045) & (x > .025) & (x < .06) & (y > .075) & (y < .155)])), 0)
    neck = np.median(lin(at(tex(q, "head", "color"), U[(P[:, 2] > 0) & (np.abs(y) < .04)])), 0); hue = np.sqrt(face * neck / neck.mean() * face.mean())     # cheeks alone are too red
    return hue * face.mean() / hue.mean() * 1.1 / ARMS, face
ARMS, LEGS = np.array([1.35, 1.35, 1.6]), np.array([1.15, 1.15, 1.25])     # how much lighter than a tone arms and legs are on every sheet
LIGHT = np.array([.40, .18, .09])     # hands of dark people are brought to this on the sheet, or they could not be made light enough again
def halves(name, m, mats):
    tri = np.where(mats == "body")[0]; lab = islands(m, tri); top = np.zeros(len(tri), bool)
    import collections
    force = cast.FORCE.get(name, {})
    for c in range(lab.max() + 1):
        i = lab == c; P = m.P[m.T[tri[i]]].reshape(-1, 3); arm = np.abs(P[:, 0]).mean() > .27; y = P[:, 1]
        t = arm or y.mean() >= .72
        if not arm and y.max() <= 1.06 and y.min() < .56 and name not in ("Male_Adult_15", "Female_Adult_06"): t = False
        top[i] = t
    return tri[top], tri[~top]
def body_tone(q, m, mats):
    tri = np.where(mats == "body")[0]; P = m.P[m.T[tri]].mean(1); h = tri[(np.abs(P[:, 0]) > .58) & (P[:, 1] < 1.0)]; return np.median(at(tex(q, "body", "color"), m.UV[m.T[h]].mean(1)), 0)

TUCK_AROUND, TUCK_UP, TUCK_LOW, TUCK_STEP = 32, 10, .80, .03
def fill_back(t, g, neck):
    """Some shirts have no cloth where the source person's long hair hid it. Closes that hole at the back up to the neck."""
    from scipy.spatial import Delaunay
    from scipy.interpolate import RBFInterpolator
    _, w = np.unique(np.round(t.P, 4), axis=0, return_inverse=True); w = w.reshape(-1); first = np.unique(w, return_index=True)[1]
    e = np.sort(np.concatenate([w[t.T][:, [i, (i + 1) % 3]] for i in range(3)]), 1); u, n = np.unique(e, axis=0, return_counts=True); rim = np.unique(u[n == 1]); P = t.P[first]
    rim = rim[(P[rim, 1] > 1.40) & (P[rim, 2] < -.112) & (np.abs(P[rim, 0]) < .09)]; B = P[rim]
    # the neckline lies a little over and outside the skin of the neck
    R = shared(g); an = np.linspace(np.pi - .95, np.pi + .95, 9); rr = np.interp((an + np.pi) % (2 * np.pi) - np.pi, R["an"], R["r"]) + .005; ring = np.c_[rr * np.sin(an), CENTRE[g] + rr * np.cos(an)]
    wide = np.abs(B[B[:, 1] > 1.46][:, 0]).min(); ring = ring[np.abs(ring[:, 0]) < wide - .001]; x = ring[:, 0]
    line = B[B[:, 1] > 1.46][:, 1].max(); top = np.c_[x, np.full(len(x), line)]; y0 = B[:, 1].min(); inside = []
    for y in np.linspace(y0, 1.462, 5)[1:]:
        r = np.interp(y, *(np.array(sorted((b[1], abs(b[0])) for b in B if abs(b[0]) > .02)).T)); inside += [(a, y) for a in np.linspace(-r, r, 7)[1:-1]]
    Q = np.r_[B[:, :2], top, [i for i in inside if i[1] < 1.455]]; near = (t.P[:, 2] < -.105) & (t.P[:, 1] > 1.28) & (np.abs(t.P[:, 0]) < .16) & (t.N[:, 2] < -.3)
    f = RBFInterpolator(t.P[near][:, :2] + np.random.default_rng(1).normal(0, 1e-5, (near.sum(), 2)), np.c_[t.P[near][:, 2], t.N[near], t.UV[near], t.W[near], t.x["ao"][near]], smoothing=1e-6, neighbors=60)
    F = f(Q); nb = len(B); src = [int(np.where((w == r) & near)[0][0]) if ((w == r) & near).any() else int(first[r]) for r in rim]
    Z = F[:, 0]; Z[nb:nb + len(top)] = np.interp(x, ring[:, 0][np.argsort(x)], ring[:, 1][np.argsort(x)]) - .001
    D = Delaunay(Q).simplices; c = Q[D].mean(1); edge = np.interp(c[:, 1], *(np.array(sorted((b[1], abs(b[0])) for b in B if abs(b[0]) > .02)).T)); D = D[(np.abs(c[:, 0]) < edge + .001) | (c[:, 1] > 1.467)]
    pos = np.c_[Q, Z]; pos[:nb] = B; N = F[:, 1:4]; N /= np.linalg.norm(N, axis=1, keepdims=True); UV = F[:, 4:6]; W = np.clip(F[:, 6:6 + t.W.shape[1]], 0, 1); W /= W.sum(1, keepdims=True)
    N[nb:nb + len(top)] = np.c_[x * 7, np.full(len(x), .3), -np.ones(len(x))] / np.linalg.norm(np.c_[x * 7, np.full(len(x), .3), -np.ones(len(x))], axis=1, keepdims=True); N[:nb] = t.N[src]; UV[:nb] = t.UV[src]; W[:nb] = t.W[src]
    want = np.cross(t.P[t.T[:, 1]] - t.P[t.T[:, 0]], t.P[t.T[:, 2]] - t.P[t.T[:, 0]]); side = np.sign((want * t.N[t.T].mean(1)).sum(1).sum())
    face = np.cross(pos[D[:, 1]] - pos[D[:, 0]], pos[D[:, 2]] - pos[D[:, 0]]); bad = np.sign((face * N[D].mean(1)).sum(1)) != side; D[bad] = D[bad][:, ::-1]
    x = {k: (np.full(len(pos), v.max() + 1) + np.arange(len(pos)) if k == "src" else np.full(len(pos), 0. if k == "skin" else 1.)).astype(v.dtype) for k, v in t.x.items()}
    new = Mesh(pos, N, UV, W, D, **x); print("  back closed with", len(D), "triangles, sheet", UV.min(0).round(2), UV.max(0).round(2))
    # and the bit of neck above it, which the hair hid too
    an = np.linspace(np.pi - .62, np.pi + .62, 9); rr = np.interp((an + np.pi) % (2 * np.pi) - np.pi, R["an"], R["r"]); rows = []
    for y, more in ((RING[g], 0.), (line - .012, .001)): rows.append(np.c_[rr * np.sin(an) + more * np.sin(an), np.full(9, y), CENTRE[g] + (rr + more) * np.cos(an)])
    sp = np.concatenate(rows); sn = np.tile(np.c_[np.sin(an), np.full(9, .15), np.cos(an)], (2, 1)); sn /= np.linalg.norm(sn, axis=1, keepdims=True); i = np.argmin(np.linalg.norm(neck.P - [.053, 1.467, -.095], axis=1)); a = np.arange(8); sT = np.r_[np.c_[a, a + 1, a + 9], np.c_[a + 1, a + 10, a + 9]]
    if np.sign((np.cross(sp[sT[:, 1]] - sp[sT[:, 0]], sp[sT[:, 2]] - sp[sT[:, 0]]) * sn[sT].mean(1)).sum()) != side: sT = sT[:, ::-1]
    sx = {k: np.full(18, {"slice": 0., "skin": 1., "ao": .8}.get(k, 0)).astype(v.dtype) for k, v in t.x.items()}; sx["src"] = (t.x["src"].max() + 5000 + np.arange(18)).astype(t.x["src"].dtype)
    j = np.linalg.norm(neck.P[None] - sp[:, None], axis=2).argmin(1); t = Mesh.join([t, new, Mesh(sp, sn, neck.UV[i] + np.c_[sp[:, 0], sp[:, 1] - line] * [-.4, .8], neck.W[j], sT, **sx)])
    b = (t.P[:, 2] < -.04) & (t.P[:, 1] > 1.15); t.x["ao"][b] = np.maximum(t.x["ao"][b], .92 * ramp(t.P[b, 1], 1.15, 1.25))
    return t   # and no shade from the hair that is gone

def chest(t, n, tid):
    """The skin a neckline shows below the wearer's own neck comes from the wearer's sheet too, so no line crosses the chest."""
    from scipy.interpolate import RBFInterpolator
    l = islands(t, np.arange(len(t.T))); v = np.zeros(len(t.P), bool)
    for i in range(l.max() + 1):
        k = np.unique(t.T[l == i])
        if np.abs(t.P[k, 0]).max() < .13 and np.median(t.x["skin"][k]) > .5: v[k] = True
    if not v.any(): return
    d = np.linalg.norm(n.P[:, None] - t.P[None, v], axis=2).min(1); near = d < max(.05, np.sort(d)[min(40, len(d) - 1)]); _, one = np.unique(np.round(n.P[near], 4), axis=0, return_index=True)
    t.UV[v] = np.clip(RBFInterpolator(n.P[near][one], n.UV[near][one], kernel="linear", degree=1)(t.P[v]), 0, 1); t.x["slice"][v] = 0; t.x["skin"][v] = 1; print("  chest", tid, v.sum(), t.UV[v].min(0).round(2), t.UV[v].max(0).round(2))
def tuck(t):
    """How much room a top leaves for trousers: where its hem is, and how far out the cloth lies, all round and at ten heights."""
    from mathutils.bvhtree import BVHTree
    from mathutils import Vector
    tri = t.T[(np.abs(t.P[t.T][..., 0]) < .27).all(1) & (t.P[t.T][..., 1].min(1) < 1.2)]; bvh = BVHTree.FromPolygons([Vector(p) for p in t.P], [tuple(map(int, k)) for k in tri])
    R = np.full((TUCK_AROUND, TUCK_UP), 9.); hem = np.zeros(TUCK_AROUND)
    for i in range(TUCK_AROUND):
        a = i / TUCK_AROUND * 2 * np.pi - np.pi; d = Vector((np.sin(a), 0, np.cos(a)))
        hit = lambda y: bvh.ray_cast(Vector((0, y, 0)), d, .5)[3]
        for j in range(TUCK_UP):
            h = hit(TUCK_LOW + j * TUCK_STEP); R[i, j] = 9. if h is None else h
        ys = [y for y in np.arange(.34, 1.1, .005) if hit(y) is not None]; hem[i] = min(ys) if ys else 1.1
    n = lambda A: np.minimum(A, np.minimum(np.roll(A, 1, 0), np.roll(A, -1, 0)))
    return hem.round(3).tolist(), np.minimum(n(R), 9).round(4).reshape(-1).tolist()

def raise_waist(m, to):
    """Trousers end where their own shirt hid them. This carries the waist up, just inside, so any top covers the edge."""
    key = np.round(m.P * 5000).astype(int); _, g = np.unique(key, axis=0, return_inverse=True); g = g.reshape(-1); import collections
    n = collections.Counter(); where = {}
    for t in m.T:
        for i, j in ((0, 1), (1, 2), (2, 0)): e = (g[t[i]], g[t[j]]); n[tuple(sorted(e))] += 1; where[tuple(sorted(e))] = (t[i], t[j])
    edge = [where[e] for e, c in n.items() if c == 1 and min(m.P[where[e][0], 1], m.P[where[e][1], 1]) > .84]
    if not edge: return m
    ids = np.unique(np.array(edge)); at_ = {v: len(m.P) + i for i, v in enumerate(ids)}; P = m.P[ids].copy(); c = np.array([0, 0, P[:, 2].mean()])
    lift = np.maximum(0, to - P[:, 1]); P[:, 1] += lift; P[:, [0, 2]] = c[[0, 2]] + (P[:, [0, 2]] - c[[0, 2]]) * (1 - .35 * lift[:, None])
    T = [m.T] + [np.array([[b, a, at_[a]], [b, at_[a], at_[b]]]) for a, b in edge]; f = lambda A: np.concatenate([A, A[ids]])
    return Mesh(np.concatenate([m.P, P]), f(m.N), f(m.UV), f(m.W), np.concatenate(T), **{k: f(v) for k, v in m.x.items()})

def make_body(args):
    """The sheet of one source person, and the top and bottom taken from it."""
    g, name, tops, bottoms, out = args; q, m, mats, V = person(name); tt, bt = halves(name, m, mats); col = tex(q, "body", "color"); tone = body_tone(q, m, mats); res = []
    sheet = name.lower()
    for x0, y0, x1, y1, dx, dy in cast.PAINT_OUT.get(name, []):
        S = col.shape[0]; a, b, c, d = int(x0 * S), int(y0 * S), int(x1 * S), int(y1 * S); src = col[b + int(dy * S):d + int(dy * S), a + int(dx * S):c + int(dx * S)].copy()
        mk = np.zeros((d - b, c - a), np.uint8); mk[4:-4, 4:-4] = 255; col = cv2.seamlessClone(src, col, mk, ((a + c) // 2, (b + d) // 2), cv2.NORMAL_CLONE)
    for x0, y0, x1, y1 in cast.SHADE_OUT.get(name, []):       # a shadow that was painted into the cloth: its folds stay
        S = col.shape[0]; a, b, c, d = int(x0 * S), int(y0 * S), int(x1 * S), int(y1 * S); r = lin(col[b:d, a:c]).astype(np.float32); y = r.mean(2); on = y > .002; want = np.median(np.r_[y[:4].ravel(), y[:d - b, :4].ravel(), y[:, -4:].ravel()])
        soft = lambda v: cv2.GaussianBlur(v, (0, 0), S / 512); base = soft(np.where(on, y, 0).astype(np.float32)) / np.maximum(soft(on.astype(np.float32)), 1e-3); k = np.where(base < want, want / np.maximum(base, 1e-3), 1).clip(1, 12)
        fade = cv2.GaussianBlur(np.pad(np.ones((d - b - 8, c - a - 8), np.float32), 4), (0, 0), 2); k = 1 + (k - 1) * fade * on; col[b:d, a:c] = (np.clip(r * k[..., None], 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)
    for x0, y0, x1, y1, h0, h1 in cast.HUE_OUT.get(name, []):
        S = col.shape[0]; a, b, c, d = int(x0 * S), int(y0 * S), int(x1 * S), int(y1 * S); r = col[b:d, a:c].copy(); hs = cv2.cvtColor(r, cv2.COLOR_RGB2HSV); mk = ((hs[..., 0] >= h0) & (hs[..., 0] <= h1) & (hs[..., 1] > 50)).astype(np.uint8) * 255; col[b:d, a:c] = cv2.inpaint(r, cv2.dilate(mk, np.ones((5, 5), np.uint8), iterations=2), 7, cv2.INPAINT_TELEA)
    c1 = small(col); s1 = surface(q, "body"); neck = neck_tone(name); dark = neck[0] < .2; mask = skin_mask(c1, tone)
    if dark:
        # the backs of dark hands are far darker than the palms: as skin they count all the same, and are brought nearer to them
        neck = LIGHT; h = tt[np.abs(m.P[m.T[tt]][..., 0]).min(1) > .56]; on = cover(m.UV[m.T[h]], SIZE, 3) > 0; r = lin(c1); y = r.mean(-1); hue = on & (r[..., 0] > 1.25 * r[..., 1]) & (r[..., 1] > .9 * r[..., 2])
        b = lambda v: cv2.GaussianBlur(v.astype(np.float32), (0, 0), 9); low = b(np.where(hue, y, 0)) / np.maximum(b(hue), 1e-3); want = np.median(y[hue]); soft = b(hue).clip(0, 1) * on
        k = 1 + ((want / np.maximum(low, 1e-3)) ** .8 - 1) * hue; c1 = np.clip((r * k[..., None]) ** (1 / 2.2) * 255, 0, 255).astype(np.uint8); mid = np.median(c1[hue], 0); mask = np.maximum(skin_mask(c1, mid), cv2.GaussianBlur(hue.astype(np.float32), (0, 0), 1)); tone = mid
    # what is skin: whole pieces of the sheet, so beige wool or pink cloth is never coloured like the wearer
    bare = {}
    for half in (tt, bt):
        l = islands(m, half); s_ = at(mask, m.UV[m.T[half]].mean(1)); bare.update((t, l[i]) for i, t in enumerate(half) if s_[l == l[i]].mean() > .8)
    isbare = np.array([t in bare for t in range(len(m.T))]); onskin = np.zeros(len(m.P), bool); onskin[m.T[isbare]] = True; m.x["bare"] = onskin.astype(float)
    # arms and legs are brought to the same step from the neck for everyone, so any head can wear any clothes
    for which, tri, want in (("arms", tt[np.abs(m.P[m.T[tt]][..., 0]).mean(1) > .16], ARMS), ("legs", bt, LEGS)):
        tri = tri[isbare[tri]]
        if not len(tri): continue
        U = m.UV[m.T[tri]]; ok = at(mask, U.mean(1)) > .6
        if ok.sum() < 6: continue
        have = lin(np.median(at(c1, U.mean(1)[ok]), 0)) / neck
        k = np.array(want) / have; mk = mask * cv2.GaussianBlur(cover(U, SIZE, 4).astype(np.float32) / 255, (0, 0), 1.5); c1 = np.clip(((lin(c1) * (1 + (k - 1) * mk[..., None])) ** (1 / 2.2)) * 255, 0, 255).astype(np.uint8); print("  skin", name, which, k.round(2))
    save(c1, f"{out}/Sheets/{sheet}_color.jpg"); save(s1, f"{out}/Sheets/{sheet}_surface.jpg")
    sm = mask; common = dict(sex=g, source=name, sheet=sheet, tone=neck.round(4).tolist())
    for tid in tops:
        t = m.take(tt)
        for x0, y0, x1, y1, by in cast.LINING_IN.get(tid, []):
            on = (t.UV[:, 0] > x0) & (t.UV[:, 0] < x1) & (t.UV[:, 1] > y0) & (t.UV[:, 1] < y1); t.P[on] += t.N[on] * by; print("  lining", tid, on.sum(), t.N[on].mean(0).round(2))
        y = t.P[:, 1]; torso = np.abs(t.P[:, 0]) < .30; long = name in ("Male_Adult_15", "Female_Adult_06")
        t.x["slice"] = np.ones(len(t.P)); t.x["skin"] = at(sm, t.UV) * t.x.pop("bare")
        if tid in cast.FILL_BACK: t = fill_back(t, g, cut(m, main_skin(m, np.where(mats == "head")[0]), RING[g], False))
        y = t.P[:, 1]; torso = np.abs(t.P[:, 0]) < .30
        if not long: same_weights(t, g, np.where(torso, 1 - ramp(y, .98, 1.08), 0))
        parts = [t]
        if name != "Female_Adult_06":
            n = cut(m, main_skin(m, np.where(mats == "head")[0]), RING[g], False); ring_fit(n, g, False); same_weights(n, g, 1 - ramp(np.abs(n.P[:, 1] - RING[g]), .01, .05)); n.x["slice"] = np.zeros(len(n.P)); n.x["skin"] = np.ones(len(n.P)); chest(t, n, tid); even_light(n, g); parts.append(n)
        top = Mesh.join(parts)
        if tid in cast.FILL_BACK: b = (top.x["slice"] == 0) & (top.P[:, 2] < -.04); top.x["ao"][b] = np.maximum(top.x["ao"][b], .8)
        hem, room = tuck(t)
        lods = versions(top, None, RING[g]); write(f"{out}/Models/{tid}_{g}.bytes", lods)
        print(tid, name, [(len(l[0].T), round(l[1] * 1000, 1)) for l in lods], "hem", min(hem), max(hem))
        res.append(("tops", dict(id=tid, **common, hem=hem, room=room, errors=[round(l[1], 4) for l in lods], triangles=[len(l[0].T) for l in lods], goesWith=cast.GOES_WITH.get(tid, []))))
    for bid in bottoms:
        b = m.take(bt); y = b.P[:, 1]; b.x["slice"] = np.full(len(b.P), 2.); b.x["skin"] = at(sm, b.UV) * b.x.pop("bare")
        b = raise_waist(b, 1.035); y = b.P[:, 1]; same_weights(b, g, ramp(y, .70, .80))
        lods = versions(b, None); write(f"{out}/Models/{bid}_{g}.bytes", lods)
        print(bid, name, [(len(l[0].T), round(l[1] * 1000, 1)) for l in lods], "waist", y.max().round(3))
        res.append(("bottoms", dict(id=bid, **common, errors=[round(l[1], 4) for l in lods], triangles=[len(l[0].T) for l in lods])))
    return res

def main(repo):
    out = repo + "/Assets/_Friendvale/Art/People/Resources/People"; os.makedirs(out + "/Models", exist_ok=True); os.makedirs(cast.WORK, exist_ok=True)
    everyone = sorted({n for g in "mf" for d in (cast.HEADS, cast.TOPS, cast.BOTTOMS) for n in d[g].values()} | {"Sports_Male_01"} | {n for g in "mf" for n in cast.RING_FROM[g]})
    with Pool(4) as p:
        p.map(person_only, everyone)
        p.map(shared, "mf"); p.map(chest_uv, "mf")
        heads = p.map(make_head, [(g, h, n, out) for g in "mf" for h, n in cast.HEADS[g].items()])
        jobs = [(g, n, [t for t, s in cast.TOPS[g].items() if s == n], [b for b, s in cast.BOTTOMS[g].items() if s == n], out) for g in "mf" for n in dict.fromkeys([*cast.TOPS[g].values(), *cast.BOTTOMS[g].values()])]
        body = [x for r in p.map(make_body, jobs, chunksize=1) for x in r]
    cat = dict(bones=[dict(name=n, parent=p) for n, p in zip(sk.NAMES, sk.PARENT)], rest=[dict(sex=g, places=np.round(sk.rest(source.load(REF[g])["bones"]), 5).reshape(-1).tolist()) for g in "mf"],
               heads=heads, tops=[x for k, x in body if k == "tops"], bottoms=[x for k, x in body if k == "bottoms"])
    json.dump(cat, open(out + "/people.json", "w"), indent=1)
def person_only(n): person(n); return None
if __name__ == "__main__": main(sys.argv[1])
