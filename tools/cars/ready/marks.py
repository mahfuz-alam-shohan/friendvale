"""Writes <car>_sheets.bytes beside each finished car: for every point of every version which sheet of metal it belongs to (panels.py) and
whether it lies hidden behind the skin (hurt.py). The game folds and loses sheets by it (Code/Runtime/Cars/CarDents.cs).
python3 marks.py <folder with the ready-made .glb files> [car...]"""
import os
import struct
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hurt
import panels

CARS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/_Friendvale/Art/Cars/Resources/Cars")
P = np.dtype([("v", "<f4", 3), ("n", "<i2", 4), ("x", "<i2", 4), ("c", "u1", 4), ("u", "<u2", 2)])


def read(path):
    d = open(path, "rb").read()
    n, levels = struct.unpack("<ii", d[4:12])
    at, out = 12 + 4 * n, []
    for _ in range(levels):
        points, solid, glass, _e = struct.unpack("<iiif", d[at:at + 16])
        p = np.frombuffer(d, P, points, at + 16)
        t = np.frombuffer(d, "<u2", solid + glass, at + 16 + points * P.itemsize).astype(int)
        at += 16 + points * P.itemsize + 2 * (solid + glass)
        c = p["c"].astype(float).copy()
        out.append(dict(V=p["v"].astype(float), N=p["n"][:, :3] / 32767., C=c, solid=t[:solid].reshape(-1, 3), glass=t[solid:].reshape(-1, 3)))
    return out


if __name__ == "__main__":
    names = sys.argv[2:] or sorted(f[:-6] for f in os.listdir(CARS) if f.endswith(".bytes") and not f.endswith("_sheets.bytes") and f != "bay.bytes")
    for n in names:
        sheets = panels.source(os.path.join(sys.argv[1], n.replace("_", "-") + ".glb"))
        whole = b""
        for i, m in enumerate(read(f"{CARS}/{n}.bytes")):
            k, h = panels.find(m, sheets), hurt.buried(m, 40 if i < 2 else 24)
            whole += (k | (h.astype("u1") << 7)).astype("u1").tobytes()
            if i == 0: print(n, dict(zip(panels.NAMES, np.bincount(k, minlength=16))), round(float(h.mean()), 2))
        open(f"{CARS}/{n}_sheets.bytes", "wb").write(whole)
