"""Draws what tools/people/film wrote. usage: film.py <repo> <dir> <m_walk> [out.mp4|out.jpg] ..."""
import sys, struct, numpy as np, dressed, stage, skeleton as sk
from dressed import skin
def load(path):
    d = open(path, "rb").read(); n, fps = struct.unpack_from("<if", d); a = np.frombuffer(d, "<f4", offset=8).reshape(n, -1); b = a[:, 3:].reshape(n, -1, 7)
    return fps, a[:, :3], b if b.shape[1] > 33 else np.concatenate([b, b[:, [5, 5, 5]]], 1)      # older films know no face
def matrices(at, bones, rest):
    from motions import from_quat
    M = np.zeros((36, 4, 4)); R = from_quat(bones[:, :4].astype(float)); M[:, :3, :3] = R; M[:, :3, 3] = bones[:, 4:] + at - np.einsum("nij,nj->ni", R, rest); M[:, 3, 3] = 1; return M
LOOKS = {"m": ("m03", "red_henley", "indigo_jeans"), "f": ("f04", "green_tee", "sky_jeans")}
class Film:
    def __init__(s, repo, size): s.w = dressed.Wardrobe(repo); s.st = stage.Stage(s.w, size)
    def people(s, parts, t):
        """parts: list of (film, sex, look, shift). A frame of everybody at time t."""
        out = []
        for (fps, at, bones), g, look, shift in parts:
            i = min(len(at) - 1, int(round(max(0, t - (.17 if g == 'f' else 0)) * fps))); key = (g, *look); q = s.w.__dict__.setdefault("made", {}).get(key)
            if q is None: q = s.w.made[key] = s.w.dress(g, *look)
            import copy; q = copy.copy(q); P, N = skin(q, matrices(at[i] + shift, bones[i], s.w.rest(g))); out.append((q, P, N))
        return out
def strip(repo, d, names, out, n=14, W=130, H=250, span=None, side=1., fov=30):
    from PIL import Image, ImageDraw
    F = Film(repo, (W, H)); im = Image.new("RGB", (W * n, (H + 12) * len(names)))
    for r, name in enumerate(names):
        f = load(f"{d}/{name}.film"); T = len(f[1]) / f[0]; a, b = (span or {}).get(name, (0, T - .05)); g = name[0]
        for i, t in enumerate(np.linspace(a, b, n)):
            k = min(len(f[1]) - 1, int(round(t * f[0]))); c = f[1][k]; im.paste(Image.fromarray(F.st.draw(F.people([(f, g, LOOKS[g], np.zeros(3))], t), (c[0] + 4.6 * side, c[1] + 1.2, c[2] + 1.2), (c[0], c[1] + .95, c[2]), fov)), (i * W, r * (H + 12)))
        ImageDraw.Draw(im).text((4, r * (H + 12) + H), f"{name} {a:.2f}-{b:.2f}s", fill="white")
    im.save(out, quality=88)
if __name__ == "__main__":
    repo, d, out = sys.argv[1:4]; names = []; span = {}
    for a in sys.argv[4:]:
        n, *s = a.split(":"); names.append(n)
        if s: span[n] = (float(s[0]), float(s[1]))
    strip(repo, d, names, out, span=span)
