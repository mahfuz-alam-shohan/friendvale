"""Checks that the game (Dresser.cs) and dressed.py dress people exactly alike. usage: same.py <repo> <folder Film wrote>"""
import sys, os, numpy as np, dressed
w = dressed.Wardrobe(sys.argv[1]); n = 0; worst = 0
for f in sorted(os.listdir(sys.argv[2])):
    g, h, t, b, lod = f.split("."); q = w.dress(g, h, t, b, int(lod)); d = open(f"{sys.argv[2]}/{f}", "rb").read(); v, i = np.frombuffer(d, "<i4", 2)
    # a corner exactly on the edge of two boxes may round either way
    P = np.frombuffer(d, "<f4", v * 5, 8).reshape(v, 5)[:, :3]; K = np.frombuffer(d, "u1", v * 20, 8 + v * 20).reshape(v, 20); T = np.frombuffer(d, "<u2", i, 8 + v * 40).reshape(-1, 3)
    assert v == len(q.P) and len(T) == len(q.T) and (T == q.T).all(), f"{f}: other triangles {v} {len(q.P)} {len(T)} {len(q.T)}"
    off = np.abs(P - q.P).max(1); e = off.max(); few = (off > 2e-4).mean(); tint = np.abs(K[:, 12:15] / 255 * 2.5 - q.tint).max(); worst = max(worst, few); assert e < 3e-2 and few < .004 and tint < .006 and (K[:, 16] // 85 == q.slice).all(), (f, e, tint); n += 1
print(n, "dressed meshes are the same, at most %.2f%% of corners rounded the other way" % (worst * 100))
