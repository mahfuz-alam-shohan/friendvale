"""Looks for clothes poking through clothes: every outfit, every movement. usage: check.py <repo> <films> [lod]"""
import sys, numpy as np, film, dressed
from scipy.spatial import cKDTree
from dressed import skin
MOMENTS = [("walk", 1.5, 2.8, 4), ("run", 2., 2.8, 5), ("jump", 1., 1.7, 4), ("jump", 4.2, 5., 4), ("sit", 1.2, 5.5, 5), ("sit", 6.6, 8.5, 3), ("steps", 2., 3.2, 4), ("spot", 1., 2., 2)]
def poses(d, g, rest):
    out = []
    for n, a, b, k in MOMENTS:
        fps, at, bones = film.load(f"{d}/{g}_{n}.film")
        for t in np.linspace(a, b, k): i = int(t * fps); out.append((f"{n} {t:.2f}", film.matrices(np.zeros(3), bones[i], rest)))
    return out
def outside(top_P, top_N, P):
    """How far (m) each point stands out of the top's surface; negative is hidden inside."""
    d, i = cKDTree(top_P).query(P, k=4); w = 1 / np.maximum(d, 1e-4) ** 2; w /= w.sum(1, keepdims=True); return (((P[:, None] - top_P[i]) * top_N[i]).sum(2) * w).sum(1), d[:, 0]
def main(repo, d, lod=0):
    w = dressed.Wardrobe(repo); worst = []
    for g in "mf":
        ps = poses(d, g, w.rest(g)); head = next(h for h in w.cat["heads"] if h["sex"] == g and not h.get("goesWith"))
        for t in (x for x in w.cat["tops"] if x["sex"] == g):
            for b in (x for x in w.cat["bottoms"] if x["sex"] == g):
                if (t.get("goesWith") or b["id"]) != b["id"] : continue
                q = w.dress(g, head["id"], t["id"], b["id"], lod); (hp, _, _, ho, _), (tp, _, _, to, _), (bp, bT, _, bo, bP) = q.parts; hem = np.array(t["hem"])
                a = (np.arctan2(bP[:, 0], bP[:, 2]) + np.pi) / (2 * np.pi) * 32; i = np.floor(a).astype(int) % 32; h = np.minimum(hem[i], hem[(i + 1) % 32]); used = np.zeros(len(bP), bool); used[bT.ravel()] = True; up = used & (bP[:, 1] > h + .012); bad = 0; most = 0; when = ""
                for nm, M in ps:
                    P, N = skin(q, M); o, dist = outside(P[to:to + len(tp.P)], N[to:to + len(tp.P)], P[bo:bo + len(bP)][up]) if up.any() else (np.zeros(1), np.zeros(1)); o = np.where(dist < .06, o, 0); k = (o > .002).sum(); bad += k
                    if o.max() > most: most = o.max(); when = nm
                worst.append((bad / len(ps), most, g, t["id"], b["id"], when, int(up.sum())))
    worst.sort(reverse=True); print("points out per pose, most out (mm):")
    for x in worst[:25]: print(f"  {x[0]:6.1f} {x[1] * 1000:6.1f}  {x[2]} {x[3]} + {x[4]}  at {x[5]}  ({x[6]} hidden points)")
    print("clean outfits:", sum(x[0] == 0 for x in worst), "of", len(worst))
if __name__ == "__main__": main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 0)
