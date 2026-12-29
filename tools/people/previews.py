"""Short videos of the movements, for looking at. usage: previews.py <repo> <films> <out folder> [name ...]"""
import sys, os, numpy as np, film, stage
CLIPS = {  # film, seconds, where the camera stands from the person, what it looks at, blocks
 "walk": ("stroll", 11, (3.3, 1.5, 3.6)), "run": ("dash", 8, (3.9, 1.4, 3.2)), "jump": ("hop", 8.6, (5.0, 1.5, 3.0)), "sit": ("sit", 11, (2.6, 1.5, 4.6)), "turn": ("round", 16, (1.0, 2.0, 6.4)), "hill": ("hill", 13.5, (4.6, 1.5, 2.6)), "stairs": ("steps", 5.5, (4.2, 1.6, .6))}
rise = lambda z: 1.2 * (1 - np.cos(np.clip(z - 2, 0, 24) / 24 * np.pi * 2))
def hill():
    z = np.linspace(2, 26, 241); y = rise(z); l, r = np.c_[z * 0 - 2.5, y, z], np.c_[z * 0 + 2.5, y, z]; top = np.concatenate([l[:-1], r[:-1], r[1:], l[:-1], r[1:], l[1:]], 1)
    side = [np.concatenate([e[:-1], e[1:], e[1:] * [1, 0, 1], e[:-1], e[1:] * [1, 0, 1], e[:-1] * [1, 0, 1]], 1) for e in (l, r)]; return np.concatenate([top, *side]).reshape(-1, 3)
HILL = [(None, hill(), (.33, .40, .22))]
def smooth(a, n):
    k = np.hanning(n + 2)[1:-1]; k /= k.sum(); b = np.pad(a, ((n // 2, n // 2), (0, 0)), "edge"); return np.stack([np.convolve(b[:, i], k, "valid") for i in range(3)], 1)
def clip(F, d, name, out, fps=30, stills=0):
    f, T, cam = CLIPS[name]; gap = .62; a, b = film.load(f"{d}/m_{f}.film"), film.load(f"{d}/f_{f}.film"); parts = [(a, "m", film.LOOKS["m"], np.array([-gap, 0, 0])), (b, "f", film.LOOKS["f"], np.array([gap, 0, 0]))]
    way = smooth((a[1] + b[1]) / 2, 61); way[:, 1] = smooth(np.maximum(a[1], 0) * [0, 1, 0], 61)[:, 1] if name in ("stairs", "hill") else 0; pics = []; ts = np.arange(int(T * fps)) / fps if not stills else np.linspace(.5, T - .5, stills)
    boxes = [((-1.3, 0, -.72), (1.3, .45, -.30), (.42, .27, .16))] if name == "sit" else [((-1.6, i * .16, 2 + i * .42), (1.6, (i + 1) * .16, 8), (.47, .45, .42)) for i in range(12)] if name == "stairs" else HILL if name == "hill" else []
    for t in ts:
        c = way[min(len(way) - 1, int(round(t * a[0])))]; pics.append(F.st.draw(F.people(parts, t), c + cam, c + [0, 1.2 if name == "jump" else .92, 0], 32, mood="noon", sun=(46, -165), boxes=boxes))
    if stills: from PIL import Image; Image.fromarray(np.concatenate(pics, 1)).save(out)
    else: stage.video(pics, out, fps)
if __name__ == "__main__":
    repo, d, out, *names = sys.argv[1:]; still = os.environ.get("STILLS"); F = film.Film(repo, (240, 300) if still else (720, 900))
    for n in names or CLIPS: clip(F, d, n, f"{out}/{n}." + ("jpg" if still else "mp4"), stills=int(still or 0)); print(n, flush=True)
