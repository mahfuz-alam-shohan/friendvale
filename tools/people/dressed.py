"""Reads the finished part files back and dresses a person, the same way the game does (Dresser.cs)."""
import struct, json, numpy as np, skeleton as sk
class Part: pass
def read(path):
    d = open(path, "rb").read(); magic, n = struct.unpack_from("<4sI", d); assert magic == b"FVP1"; o = 8; out = []
    def arr(t, c, k):
        nonlocal o
        a = np.frombuffer(d, t, c * k, o).reshape(c, k); o += a.nbytes; return a
    for _ in range(n):
        v, i, e = struct.unpack_from("<IIf", d, o); o += 12; p = Part(); p.error = e
        p.P = arr("<i2", v, 3) / 16000; p.N = arr("i1", v, 3) / 127; p.Tn = arr("i1", v, 4) / 127; p.UV = arr("<u2", v, 2) / 65535
        x = arr("u1", v, 3); p.slice = x[:, 0].astype(int); p.skin = x[:, 1] / 255; p.ao = x[:, 2] / 255; p.B = arr("u1", v, 4).astype(int); p.W = arr("u1", v, 4) / 255; p.T = arr("<u2", i // 3, 3).astype(int); out.append(p)
    return out
def tuck_in(P, T, top):
    """Draws the trousers in under the hem of the top, and drops what lies well above the hem. The same sums as Dresser.cs."""
    n = 32; hem = np.array(top["hem"]); room = np.array(top["room"]).reshape(n, 10)
    a = (np.arctan2(P[:, 0], P[:, 2]) + np.pi) / (2 * np.pi) * n; i = np.floor(a).astype(int); f = a - i; i %= n; j = (i + 1) % n
    h = hem[i] * (1 - f) + hem[j] * f; y = np.clip((P[:, 1] - .80) / .03, 0, 8.999); k = np.floor(y).astype(int)
    r = np.minimum(np.minimum(room[i, k], room[j, k]), np.minimum(room[i, k + 1], room[j, k + 1])); lo = np.minimum(np.where(P[:, 1] < .80, 9, r), 9)
    # below the hem the limit opens out again
    kh = np.clip(np.ceil((h - .80) / .03).astype(int), 0, 9); rh = np.minimum(room[i, kh], room[j, kh]); limit = np.where(P[:, 1] >= h, lo, rh + (h - P[:, 1]) * 1.0) - .009
    d = np.hypot(P[:, 0], P[:, 2]); s = np.where(d > limit, np.maximum(limit, .03) / np.maximum(d, 1e-6), 1.); Q = P.copy(); Q[:, 0] *= s; Q[:, 2] *= s
    gone = P[:, 1] > h + .05; return Q, T[~gone[T].all(1)]
class Wardrobe:
    def __init__(s, repo):
        s.dir = repo + "/Assets/_Friendvale/Art/People/Resources/People"; s.cat = json.load(open(s.dir + "/people.json")); s.models = {}
    def find(s, kind, id, g): return next(x for x in s.cat[kind] if x["id"] == id and x["sex"] == g)
    def model(s, f): return s.models.setdefault(f, read(f"{s.dir}/Models/{f}.bytes"))
    def rest(s, g): r = np.array(next(r for r in s.cat["rest"] if r["sex"] == g)["places"]).reshape(-1, 3); return np.concatenate([r, r[[5, 5, 5]]])      # mouth and brows hang on the head
    def dress(s, g, head, top, bottom, lod=0):
        h, t, b = s.find("heads", head, g), s.find("tops", top, g), s.find("bottoms", bottom, g); o = 0; q = Part(); q.parts = []
        for e, f in ((h, head), (t, f"{top}_{g}"), (b, f"{bottom}_{g}")):
            p = s.model(f)[lod]; T = p.T
            P = p.P
            if e is b: P, T = tuck_in(P, T, t)
            tint = np.ones((len(p.P), 3))
            if e is not h: r = np.clip(np.array(h["tone"]) / np.maximum(e["tone"], 1e-3), .05, 2.5); tint = np.where((p.slice > 0)[:, None], 1 + (r - 1) * p.skin[:, None], 1)
            q.parts.append((p, T, tint, o, P)); o += len(p.P)
        c = lambda f: np.concatenate([f(p) for p in q.parts]); q.P = c(lambda p: p[4]); q.N = c(lambda p: p[0].N); q.UV = c(lambda p: p[0].UV); q.B = c(lambda p: p[0].B); q.W = c(lambda p: p[0].W); q.slice = c(lambda p: p[0].slice); q.ao = c(lambda p: p[0].ao); q.skin = c(lambda p: p[0].skin); q.Tn = c(lambda p: p[0].Tn); q.tint = c(lambda p: p[2]); q.T = c(lambda p: p[1] + p[3])
        q.sheets = [head, t["sheet"], b["sheet"], head]; q.g = g; q.count = [len(p[1]) for p in q.parts]; return q
def skin(q, M):
    """M: 36 (or 33: a calm face) world matrices (4x4) that carry the rest pose to the pose."""
    if len(M) == 33: M = np.concatenate([M, M[[5, 5, 5]]])
    A = (M[q.B] * q.W[..., None, None]).sum(1); P = np.einsum("vij,vj->vi", A[:, :3, :3], q.P) + A[:, :3, 3]; N = np.einsum("vij,vj->vi", A[:, :3, :3], q.N); q.Tskin = np.c_[np.einsum("vij,vj->vi", A[:, :3, :3], q.Tn[:, :3]), q.Tn[:, 3]]; return P, N / np.maximum(1e-9, np.linalg.norm(N, axis=1, keepdims=True))
def pose_from_source(npz, frame, g, w):
    """Source motion frame -> the 33 matrices."""
    a = npz; nm = a["names"].tolist(); G = a["G"][frame % len(a["G"])]; R0 = w.restrot[g]; n = len(sk.BONES); rest = w.rest(g)[:n]; D = np.zeros((n, 3, 3)); at = np.zeros((n, 3))
    for i in range(n):
        rs = []
        for b in sk.members(i):
            r = G[nm.index(b)][:3, :3]; r = r / np.linalg.norm(r, axis=0); r0 = R0[b][:3, :3]; r0 = r0 / np.linalg.norm(r0, axis=0); rs.append(r @ r0.T)
        u, _, vt = np.linalg.svd(np.mean(rs, 0)); D[i] = sk.AXES @ (u @ vt) @ sk.AXES.T
        p = sk.PARENT[i]; at[i] = sk.unity(G[nm.index("Bip01 Pelvis")][:3, 3]) if p < 0 else at[p] + D[p] @ (rest[i] - rest[p])
    M = np.zeros((n, 4, 4)); M[:, :3, :3] = D; M[:, :3, 3] = at - np.einsum("nij,nj->ni", D, rest); M[:, 3, 3] = 1; return M
