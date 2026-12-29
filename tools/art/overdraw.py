"""How often the phone works out each pixel of a crown: leaves behind leaves cost work nobody sees.
nature.py runs it on every tree and stops when one goes over the limit in docs/speed-budget.md.

    python3 tools/art/overdraw.py <folder with leaves.png>      prints every kind
"""
import math
import sys

import numpy as np

LIMIT = 2.5


def crown(p, sheet, away=17.0, height=360, off=22.0):
    """Pixels worked out, and pixels seen, for one tree from `away` metres; leaves front first, from up to `off` degrees aside, as in TreeField."""
    import nature as N
    eye = np.array([0, 1.7, -away]); v = N.seen(p, eye=eye)[0]; uv = np.array(p.uv); t = np.array(p.t).reshape(-1, 3); leaf = np.array(p.co)[t[:, 0], 1] > 0
    a = math.radians(off); key = -(np.array(p.v)[t[:, 0]] @ np.array([math.sin(a), 0, -math.cos(a)])) + np.where(leaf, 0, 1000); t = t[np.argsort(key, kind="stable")]
    f = height / 2 / math.tan(math.radians(29)); q = v - eye; z = q[:, 2]; W, H = height * 2, height; x = q[:, 0] / z * f + W / 2; y = H * .72 - q[:, 1] / z * f
    near = np.full((H, W), 1e9); worked = 0; h, w = sheet.shape
    for i in t:
        x0, x1, y0, y1 = max(0, int(x[i].min())), min(W - 1, int(x[i].max()) + 1), max(0, int(y[i].min())), min(H - 1, int(y[i].max()) + 1)
        d = (y[i[1]] - y[i[2]]) * (x[i[0]] - x[i[2]]) + (x[i[2]] - x[i[1]]) * (y[i[0]] - y[i[2]])
        if x1 <= x0 or y1 <= y0 or abs(d) < 1e-6: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        a0 = ((y[i[1]] - y[i[2]]) * (X - x[i[2]]) + (x[i[2]] - x[i[1]]) * (Y - y[i[2]])) / d; a1 = ((y[i[2]] - y[i[0]]) * (X - x[i[2]]) + (x[i[0]] - x[i[2]]) * (Y - y[i[2]])) / d; a2 = 1 - a0 - a1
        zz = a0 * z[i[0]] + a1 * z[i[1]] + a2 * z[i[2]]; s = near[y0:y1, x0:x1]; m = (a0 >= 0) & (a1 >= 0) & (a2 >= 0) & (zz < s); worked += int(m.sum())
        U, V = (a0 * uv[i[0], k] + a1 * uv[i[1], k] + a2 * uv[i[2], k] for k in (0, 1))
        m &= sheet[((1 - V) * h).astype(int).clip(0, h - 1), (U * w).astype(int).clip(0, w - 1)] > 102; s[m] = zz[m]
    return worked, int((near < 1e8).sum())


def check(models, path):
    from PIL import Image
    sheet = np.asarray(Image.open(path).convert("RGBA"))[..., 3]; over = []
    for m in models:
        if "#" in m.name or not any(np.array(m.co)[:, 1] > 0) or len(m.t) < 900: continue
        worked, seen = crown(m, sheet); r = worked / max(1, seen); print(f"{m.name} {r:.2f}", end="; ")
        if r > LIMIT: over.append(m.name)
    print("times worked out per pixel")
    if over: raise SystemExit(f"Too much hidden work in {over}: more than {LIMIT} times per pixel. Fewer or smaller tufts, or fuller pictures of them.")


if __name__ == "__main__":
    folder = sys.argv[1]; sys.argv = ["nature", folder, "x", "x"]
    import nature
    nature.SHEET = folder + "/leaves.png"; check(nature.grow_all(), nature.SHEET)
