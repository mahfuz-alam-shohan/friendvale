"""Gives the finished heads a face that can move and that rests kindly. Run once after parts.py; a head that has it already is left alone.
usage: faces.py <repo>
Three bones more than the movements know (Bone.MouthL, MouthR, Brow): the game only shifts them with the head (Person.cs). The weights come from the
source's own face bones, matched by place. The rest face is changed in the mesh itself: these people were photographed with a set mouth and low brows."""
import sys, glob, os, numpy as np, dressed, source, skeleton as sk
from scipy.spatial import cKDTree
MOUTH_L, MOUTH_R, BROW = 33, 34, 35
SHARE = {"MouthCorner": 1., "Cheek": .4, "Upperlip": .4, "MouthBottom": .3}
BROWS = {"MMiddleEyebrow": .8, "LInnerEyebrow": 1., "RInnerEyebrow": 1., "LOuterEyebrow": .7, "ROuterEyebrow": .7}
# to the side (away from the middle), up, forward; millimetres
CALM = {"MouthCorner": (.6, 1.9, -.5), "Cheek": (0, .5, .3), "InnerEyebrow": (.5, 1.5, 0), "MMiddleEyebrow": (0, 1.1, 0), "OuterEyebrow": (0, .4, 0)}
def weights(head, g, P):
    s = source.load(head["source"]); names = [b[0].replace("Bip01 ", "") for b in s["bones"]]; ix = {n: k for k, n in enumerate(names)}
    d, i = cKDTree(sk.unity(s["V"])).query(P); W = np.zeros((len(P), len(names)))
    for v, k in enumerate(i):
        if d[v] < .004:
            for n, x in s["W"][k]: W[v, ix[n.replace("Bip01 ", "")]] += x
    return names, W / np.maximum(W.sum(1, keepdims=True), 1e-6)
def give(p, head, g, calm=CALM):
    """New places and weights of one version of a head."""
    names, F = weights(head, g, p.P); D = np.zeros((len(p.P), 36)); np.add.at(D, (np.arange(len(D))[:, None], p.B), p.W); P = p.P.copy()
    for k, n in enumerate(names):
        for part, (x, y, z) in calm.items():
            if n.endswith(part): P += F[:, k:k + 1] * np.array([{"L": -x, "R": x}.get(n[0], 0), y, z]) / 1000
        if n in BROWS: to, share = BROW, BROWS[n]
        else:
            to = {"L": MOUTH_L, "R": MOUTH_R}.get(n[0]); share = next((v for a, v in SHARE.items() if n[1:] == a), 0)
        if not share: continue
        own = sk.fold("Bip01 " + n); x = np.minimum(F[:, k] * share, D[:, own]); D[:, own] -= x; D[:, to] += x
    B = np.argsort(-D, 1)[:, :4]; W = np.take_along_axis(D, B, 1); return P, B, W / W.sum(1, keepdims=True)
def patch(path, head):
    """Writes the first two versions anew, byte for byte the same but for places and weights."""
    import struct
    d = bytearray(open(path, "rb").read()); lods = dressed.read(path); o = 8
    if max(l.B.max() for l in lods) > 32: return False
    for n, p in enumerate(lods):
        v, i, _ = struct.unpack_from("<IIf", d, o); o += 12
        if n < 3:
            P, B, W = give(p, head, head["sex"])
            d[o:o + 6 * v] = np.clip(np.round(P * 16000), -32767, 32767).astype("<i2").tobytes()
            if n < 2: b = np.floor(W * 255).astype(int); b[:, 0] += 255 - b.sum(1); a = o + v * (6 + 3 + 4 + 4 + 3); d[a:a + 4 * v] = B.astype(np.uint8).tobytes(); d[a + 4 * v:a + 8 * v] = b.astype(np.uint8).tobytes()
        o += v * (6 + 3 + 4 + 4 + 3 + 4 + 4) + i * 2
    assert o == len(d); open(path, "wb").write(d); return True
if __name__ == "__main__":
    w = dressed.Wardrobe(sys.argv[1])
    for h in w.cat["heads"]: print(h["id"], h["sex"], "done" if patch(f"{w.dir}/Models/{h['id']}.bytes", h) else "has it already")
