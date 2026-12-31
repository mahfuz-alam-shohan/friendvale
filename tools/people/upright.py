"""How upright people stand. usage: upright.py <folder Film wrote> [script ...]   Degrees off the vertical, a second and more after coming to rest."""
import sys, numpy as np, film, skeleton as sk
I = sk.INDEX
def angles(B):
    """body: middle of the ankles to the neck; hips, shoulders: how far one side hangs; head: one ear lower than the other."""
    P = B[:, :, 4:]; ank = (P[:, I["FootL"]] + P[:, I["FootR"]]) / 2; lat = P[:, I["ThighR"]] - P[:, I["ThighL"]]; lat[:, 1] = 0; lat /= np.linalg.norm(lat, axis=1, keepdims=True); fwd = np.cross(lat, [0, 1, 0])
    a = lambda v, d: np.degrees(np.arctan2((v * d).sum(1), v[:, 1])); hang = lambda x, y: np.degrees(np.arcsin((P[:, I[x]] - P[:, I[y]])[:, 1] / np.linalg.norm(P[:, I[x]] - P[:, I[y]], axis=1)))
    q = B[:, I["Head"], :4]; x, y, z, w = q.T; ear = np.degrees(np.arcsin(2 * (x * y + w * z)))
    return {"side": a(P[:, I["Neck"]] - ank, lat), "front": a(P[:, I["Neck"]] - ank, fwd), "trunk": a(P[:, I["Neck"]] - P[:, I["Hips"]], lat), "hips": hang("ThighR", "ThighL"), "shoulders": hang("ArmR", "ArmL"), "head": ear}
def rests(f, wait=.8):
    """Stretches in which neither the body nor a foot moves, beginning `wait` seconds after it all came to rest."""
    A = f[1][:, None] + f[2][:, [I["FootL"], I["FootR"]], 4:]; v = np.linalg.norm(np.gradient(np.concatenate([f[1][:, None], A], 1), axis=0), axis=2).max(1) * f[0]; n = int(wait * f[0])
    s = np.r_[False, v < .03, False]; d = np.flatnonzero(np.diff(s.astype(int))); return [(a + n, b) for a, b in zip(d[::2], d[1::2]) if b - a > n + 10]
if __name__ == "__main__":
    bad = False
    for g in "mf":
        for name in sys.argv[2:] or ["stand", "rest", "kerb", "offslope"]:
            f = film.load(f"{sys.argv[1]}/{g}_{name}.film")
            for a, b in rests(f):
                w = {k: np.abs(v[a:b]).max() for k, v in angles(f[2]).items()}
                over = w["side"] > 4.5 or w["front"] > 4.5 or w["trunk"] > 4 or w["hips"] > 6 or w["shoulders"] > 5 or w["head"] > 6; bad |= over
                print(g, f"{name:9s} {a / f[0]:5.1f}-{b / f[0]:5.1f} s", "  ".join(f"{k} {v:4.1f}" for k, v in w.items()), "  LEANS" if over else "")
    sys.exit(bad)
