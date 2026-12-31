"""Ready-made machines by vinish.dev (CC BY 4.0, see docs/art-credits.md) turned into pieces of our kit: their own shapes and
colours, on our one picture sheet, so a whole workshop is drawn in one go. The files are in tools/art/machines."""
import json
import os
import re
import struct

import numpy as np

from kit import LAYERS, TILE, UP, V, Model, unit

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "machines")
_files = {}
TYPES = {5120: "i1", 5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}
GLOW = ("Glow", "Neon")


def _open(name):
    if name not in _files:
        d = open(f"{HERE}/{name}.glb", "rb").read()
        n = struct.unpack("<I", d[12:16])[0]
        _files[name] = (json.loads(d[20:20 + n]), d[28 + n:])
    return _files[name]


def _data(g, b, i):
    a = g["accessors"][i]
    v = g["bufferViews"][a["bufferView"]]
    k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
    t = np.dtype(TYPES[a["componentType"]])
    s = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    step = v.get("byteStride", t.itemsize * k)
    raw = np.frombuffer(b, "u1", step * (a["count"] - 1) + t.itemsize * k, s)
    out = np.lib.stride_tricks.as_strided(raw, (a["count"], t.itemsize * k), (step, 1)).copy().view(t).reshape(-1, k)
    if a.get("normalized"):
        out = out.astype("f8") / np.iinfo(t).max
    return out


def _matrix(n, rest):
    m = np.eye(4)
    if "matrix" in n:
        return np.array(n["matrix"], float).reshape(4, 4).T
    x, y, z, w = n.get("rotation", (0, 0, 0, 1))
    r = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    s = n.get("scale", (1, 1, 1))
    m[:3, :3] = r * (np.array(s) if min(np.abs(s)) > 1e-3 or not rest else 1.0)
    m[:3, 3] = n.get("translation", (0, 0, 0))
    return m


def parts(name, lod=1):
    """Every named part of a machine: (name, where its own middle is, triangles' corners, normals, material names)."""
    g, b = _open(name)
    N = g["nodes"]
    out = {}

    def walk(i, m):
        n = N[i]
        m = m @ _matrix(n, True)
        nm = n.get("name", "")
        L = 1 if "_LOD1" in nm else 2 if "_LOD2" in nm else 0
        if "mesh" in n and not nm.startswith("COL") and L == lod:
            key = re.sub(r"_LOD\d", "", nm)
            P, Q, M = [], [], []
            for p in g["meshes"][n["mesh"]]["primitives"]:
                idx = _data(g, b, p["indices"]).ravel().astype(int)
                v, q = _data(g, b, p["attributes"]["POSITION"])[idx], _data(g, b, p["attributes"]["NORMAL"])[idx]
                v = v @ m[:3, :3].T + m[:3, 3]
                q = q @ np.linalg.inv(m[:3, :3])
                P.append(v.reshape(-1, 3, 3)); Q.append(q.reshape(-1, 3, 3)); M += [p.get("material", 0)] * (len(idx) // 3)
            out[key] = (m[:3, 3] * [1, 1, -1], np.concatenate(P) * [1, 1, -1], np.concatenate(Q) * [1, 1, -1], np.array(M))
        for c in n.get("children", []):
            walk(c, m)
    for i in g["scenes"][lod]["nodes"]:
        walk(i, np.eye(4))
    return out


def _loose(P):
    """Which triangles hang together (by shared corners)."""
    key = np.round(P.reshape(-1, 3), 4)
    _, inv = np.unique(key, axis=0, return_inverse=True)
    inv = inv.reshape(-1, 3)
    up = np.arange(inv.max() + 1)
    while True:
        lo = up[inv].min(1)
        new = up.copy()
        for k in range(3):
            np.minimum.at(new, inv[:, k], lo)
        new = new[new]
        if (new == up).all():
            return up[inv[:, 0]]
        up = new


def machine(name, take=".*", drop=None, lod=1, about=None, low=0.0, skip=(), colours=None, model=None, at=(0, 0, 0), yaw=0.0):
    """The parts whose name fits `take` (and not `drop`) as one piece of the kit.
    low: loose pieces that end below this height are left out (their own show floor); skip: materials to leave out;
    colours: material name -> another colour; about: the part whose middle becomes the piece's own zero."""
    g, _ = _open(name)
    mats = g["materials"]
    m = Model(model or name)
    m.lamps = []
    zero = V(0, 0, 0)
    P, Q, M = [], [], []
    for k, (mid, p, q, mm) in parts(name, lod).items():
        if about and re.fullmatch(about, k):
            zero = mid
        if not re.fullmatch(take, k) or (drop and re.fullmatch(drop, k)):
            continue
        P.append(p); Q.append(q); M.append(mm)
    P, Q, M = np.concatenate(P), np.concatenate(Q), np.concatenate(M)
    if low > 0:
        g_ = _loose(P)
        top = np.full(g_.max() + 1, -9.0)
        np.maximum.at(top, g_, P[:, :, 1].max(1))
        keep = top[g_] > low
        P, Q, M = P[keep], Q[keep], M[keep]
    for p, q, i in zip(P, Q, M):
        a = mats[i]
        nm = a.get("name", "")
        if nm in skip or nm == "Collision":
            continue
        pb = a.get("pbrMetallicRoughness", {})
        c = np.clip(np.array(pb.get("baseColorFactor", (1, 1, 1, 1))[:3], float), 0, 1) ** (1 / 2.2)
        metal = pb.get("metallicFactor", 1.0) > 0.4
        if colours and nm in colours:
            c = np.array(colours[nm], float)
        layer = "concrete" if nm.startswith(("Paver", "Kerb", "Conc")) else "metal" if metal and c.mean() > 0.35 else "paint"
        if layer == "metal":
            c = np.clip(c * 1.12, 0, 1)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        if np.dot(n, q.sum(0)) < 0:
            p, q = p[::-1], q[::-1]
            n = -n
        k = int(np.argmax(np.abs(n)))
        t = TILE[layer]
        uv = [((c_[2] if k == 0 else c_[0]) / t, (c_[2] if k == 1 else c_[1]) / t) for c_ in p]
        s = len(m.v)
        for j in range(3):
            m.v.append(p[j] - zero); m.n.append(unit(q[j])); m.uv.append(uv[j])
            m.la.append(LAYERS.index(layer)); m.sp.append(5.0 if nm.startswith(GLOW) else 0.0); m.co.append((1.0,) + tuple(c))
        m.t += [s, s + 1, s + 2]
    m.weld()
    if any(at) or yaw:
        o = Model(m.name)
        o.add(m, at, yaw)
        o.lamps = []
        return o
    return m


def middles(name, start):
    """Where the links of a hose hang, from first to last."""
    p = parts(name, 1)
    k = [(int(n.rsplit("_", 1)[1]), z) for n, (z, *_) in p.items() if re.fullmatch(start + r"_\d+", n)]
    return [z for _, z in sorted(k, key=lambda q: q[0])]


if __name__ == "__main__":
    for n in sorted(os.listdir(HERE)):
        for lod in (1, 2):
            x = machine(n[:-4], lod=lod)
            lo, hi = x.size()
            print(n, lod, x.tris, len(x.v), np.round(lo, 2), np.round(hi, 2))
