"""People for the camera right in their face (story scenes): the same heads with all the bones the source has, so they can talk, smile and frown.
Everyday people keep their 33 bones; a scene loads this version only while it needs it, and it stands in the very same place.
usage: closeup.py <repo> <picture.jpg>   draws the check picture; `extra(head)` gives the weights and bones to write out when stories begin."""
import sys, numpy as np, dressed, source, stage, skeleton as sk
from scipy.spatial import cKDTree
FACE = ["MJaw", "MBottomLip", "MTongue", "LMouthBottom", "RMouthBottom", "MUpperLip", "LMouthCorner", "RMouthCorner", "LUpperLip", "RUpperLip", "LCheek", "RCheek", "MNose", "LMasseter", "RMasseter", "LCaninus", "RCaninus", "LOuterEyebrow", "ROuterEyebrow", "LInnerEyebrow", "RInnerEyebrow", "MMiddleEyebrow", "LEyeBlinkTop", "REyeBlinkTop", "LEyeBlinkBottom", "REyeBlinkBottom", "LEye", "REye"]
def extra(w, g, head):
    """For every corner of a head: its weights on all source bones. The places are matched, so it works on the finished file."""
    item = w.find("heads", head, g); s = source.load(item["source"]); names = [b[0] for b in s["bones"]]; p = w.model(head)[0]; V = sk.unity(s["V"]); d, i = cKDTree(V).query(p.P); W = np.zeros((len(p.P), len(names)))
    ix = {n: k for k, n in enumerate(names)}
    for v, k in enumerate(i):
        if d[v] < .004:
            for n, x in s["W"][k]: W[v, ix[n]] += x
    at = np.array([sk.unity(np.array(b[2])[:3, 3]) for b in s["bones"]]); return names, at, W / np.maximum(W.sum(1, keepdims=True), 1e-6), d < .004
FEEL = {  # how far (mm: to the person's left, up, forward) a part of the face moves
 "calm": {}, "smile": {"LMouthCorner": (5, 7, -3), "RMouthCorner": (-5, 7, -3), "LCheek": (0, 3, 2), "RCheek": (0, 3, 2), "LEyeBlinkBottom": (0, 1.5, 0), "REyeBlinkBottom": (0, 1.5, 0)},
 "talk": {"MJaw": (0, -9, -2), "MBottomLip": (0, -9, 1), "LMouthBottom": (0, -7, 0), "RMouthBottom": (0, -7, 0), "MTongue": (0, -7, 0), "MUpperLip": (0, 1, 1)},
 "worried": {"LInnerEyebrow": (-1, 5, 0), "RInnerEyebrow": (1, 5, 0), "LOuterEyebrow": (0, -2, 0), "ROuterEyebrow": (0, -2, 0), "LMouthCorner": (0, -4, 0), "RMouthCorner": (0, -4, 0)},
 "blink": {"LEyeBlinkTop": (0, -10.5, 1.5), "REyeBlinkTop": (0, -10.5, 1.5)}}
def feel(w, g, q, head, how):
    names, at, W, ok = extra(w, g, head); n = len(W); P = q.P.copy()
    for b, (x, y, z) in FEEL[how].items():
        k = [i for i, m in enumerate(names) if m.replace("Bip01 ", "") == b]
        if not k: print("  no bone", b); continue
        P[:n] += W[:, k[0]][:, None] * np.array([-x, y, z]) / 1000
    return P
if __name__ == "__main__":
    from PIL import Image
    w = dressed.Wardrobe(sys.argv[1]); st = stage.Stage(w, (300, 380)); rows = []
    for g, look in (("f", ("f04", "green_tee", "sky_jeans")), ("m", ("m03", "red_henley", "indigo_jeans"))):
        q = w.dress(g, *look); H = w.rest(g)[sk.INDEX["Head"]]; r = []
        for how in FEEL: P = feel(w, g, q, look[0], how); r.append(st.draw([(q, P, q.N)], (H[0] + .22, H[1] + .10, H[2] + .75), (H[0], H[1] + .07, H[2]), 26, sun=(40, -150)))
        rows.append(np.concatenate(r, 1))
    Image.fromarray(np.concatenate(rows)).save(sys.argv[2], quality=92)
