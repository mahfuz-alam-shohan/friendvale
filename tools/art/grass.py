"""Grass, tall grass and flowers for the ground sheet (4 x 4 cells of 512 px), drawn blade by blade.
Every tuft grows out of a narrow root and opens like a fan of bent blades: the game turns each one to the viewer
(Grass.shader), so there is no flat strip to see and no cut-off foot.

    python3 tools/art/grass.py <out folder>
"""
import math
import random
import sys

import numpy as np
from PIL import Image, ImageDraw

# Must match GrassField.cs: which cells belong to which growth.
CELLS = ["grass0", "grass1", "grass2", "grass3", "tall0", "tall1", "tall2", "seed0", "white0", "yellow0", "purple0", "red0", "blue0", "clover0", "white1", "yellow1"]
S, K = 512, 4            # cell, and how much larger it is drawn


def mix(a, b, t): return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


class Tuft:
    def __init__(self, seed):
        self.r = random.Random(seed); self.im = Image.new("RGBA", (S * K, S * K), (0, 0, 0, 0)); self.d = ImageDraw.Draw(self.im)

    def at(self, x, y): return (.5 + x) * S * K, (1 - y) * S * K          # x -0.5..0.5, y 0..1 up

    def line(self, x, lean, length, curl, n=12, foot=-.01):
        """A stem's middle line: sets off at `lean` from upright and bends over more and more."""
        p = [(x, foot)]; a = lean
        for i in range(n):
            a += curl / n * (.3 + 1.4 * i / n); p.append((p[-1][0] + math.sin(a) * length / n, p[-1][1] + math.cos(a) * length / n))
        return p

    def blade(self, x, lean, length, curl, wide, root, mid, tip, back, foot=-.01):
        p = self.line(x, lean, length, curl, foot=foot); n = len(p) - 1; left, right = [], []
        for i, (px, py) in enumerate(p):
            q = p[min(n, i + 1)]; o = p[max(0, i - 1)]; dx, dy = q[0] - o[0], q[1] - o[1]; L = math.hypot(dx, dy) or 1; t = i / n; w = wide * (.62 + .9 * t) * (1 - t ** 2.2) * .5
            left.append((px - dy / L * w, py + dx / L * w)); right.append((px + dy / L * w, py - dx / L * w))
        for i in range(n):
            t = (i + .5) / n; c = mix(root, mid, min(1, t * 2.6)) if t < .38 else mix(mid, tip, (t - .38) / .62); c = tuple(int(max(0, min(255, v * back))) for v in c)
            m0, m1 = ((left[i][0] + right[i][0]) / 2, (left[i][1] + right[i][1]) / 2), ((left[i + 1][0] + right[i + 1][0]) / 2, (left[i + 1][1] + right[i + 1][1]) / 2)
            self.d.polygon([self.at(*q) for q in (left[i], left[i + 1], m1, m0)], fill=c + (255,)); lit = tuple(int(min(255, v * 1.16)) for v in c)     # a fold along the middle
            self.d.polygon([self.at(*q) for q in (m0, m1, right[i + 1], right[i])], fill=lit + (255,))
        return p

    def blades(self, n, short, long_, wide, green, spread=.055, open_=.62, dry=.10):
        r = self.r
        for i in range(n):
            back = .62 + .42 * i / n; side = r.gauss(0, 1); side = max(-1.7, min(1.7, side)); L = short + (long_ - short) * r.random() ** .8; L *= 1 - .16 * abs(side)
            g = mix(green, (green[0] * 1.14, green[1] * 1.03, green[2] * .88), r.random()); g = mix(g, (green[0] * .82, green[1] * .95, green[2] * 1.1), r.random() * .6)
            if r.random() < dry: g = mix(g, (168, 152, 92), .55)
            tip = mix(g, (min(255, g[0] * 1.35 + 14), min(255, g[1] * 1.18 + 10), g[2] * 1.05), .8)
            x = side * spread * .6 + r.gauss(0, 1) * spread * .4; lean = side * open_ * .42 + r.gauss(0, .10); curl = (lean * 1.1 + r.gauss(0, .35)) * (.5 + r.random())
            while True:
                p = self.line(x, lean, L, curl)
                if max(abs(q[0]) for q in p) < .485 and max(q[1] for q in p) < .985: break
                L *= .94; lean *= .94; curl *= .94
            self.blade(x, lean, L, curl, wide * (.7 + .6 * r.random()), mix(g, (34, 44, 22), .62), g, tip, back)

    def turf(self, n, low, high, wide, green, across=.40, dry=.08):
        """A wide, low piece of grown-over ground: blades side by side from edge to edge, shorter and thinner towards the
        edges, so that neighbours run into one another. The card is twice as wide as high, so everything leans half as much here.
        The feet stand on a rounded patch, the ones in front lowest: a straight foot would show as a cut-off strip."""
        r = self.r
        for i in range(n):
            back = .70 + .32 * i / n; u = max(-1, min(1, r.gauss(0, .46))); edge = 1 - .62 * abs(u) ** 1.7; L = (low + (high - low) * r.random() ** 1.1) * edge
            g = mix(green, (green[0] * 1.12, green[1] * 1.03, green[2] * .9), r.random()); g = mix(g, (green[0] * .84, green[1] * .93, green[2] * 1.08), r.random() * .7)
            if r.random() < dry: g = mix(g, (158, 146, 92), .5)
            x = u * across; lean = u * .20 + r.gauss(0, .13); curl = lean * 1.3 + r.gauss(0, .42)
            foot = .17 * u * u + .13 * (1 - i / n) * (1 - u * u) + .03 * r.random() - .01
            while True:
                p = self.line(x, lean, L, curl, foot=foot)
                if max(abs(q[0]) for q in p) < .49 and max(q[1] for q in p) < .985: break
                L *= .92; lean *= .85; curl *= .85
            self.blade(x, lean, L, curl, wide * (.65 + .7 * r.random()) * (.6 + .4 * edge), mix(g, (52, 66, 34), .5), g, mix(g, (g[0] * 1.2 + 8, g[1] * 1.12 + 6, g[2] * 1.04), .8), back, foot)

    def ears(self, n, stem, ear):
        """Thin stalks with loose heads of seed, no two at one height."""
        r = self.r
        for i in range(n):
            back = .74 + .30 * i / n; side = (i * .618 % 1 - .5) * 2; lean = side * .30 + r.gauss(0, .05); L = .60 + .34 * r.random(); curl = lean * .9 + r.gauss(0, .14); x = side * .05 + r.gauss(0, .012)
            while True:
                p = self.line(x, lean, L, curl, 16)
                if max(abs(q[0]) for q in p) < .46 and max(q[1] for q in p) < .97: break
                L *= .95; lean *= .95; curl *= .95
            c = tuple(int(v * back) for v in stem); self.d.line([self.at(*q) for q in p], fill=c + (255,), width=int(.0065 * S * K), joint="curve")
            size = .16 + .10 * r.random(); tone = mix(ear, (ear[0] * .84, ear[1] * .86, ear[2] * .74), r.random())
            for q in range(46):
                t = q / 45; k = (1 - size * (1 - t) / L) * 16; j = min(15, int(k)); px = p[j][0] + (p[j + 1][0] - p[j][0]) * (k - j); py = p[j][1] + (p[j + 1][1] - p[j][1]) * (k - j)
                w = .014 * math.sin(math.pi * min(1, .16 + .84 * t) ** .8) + .002; s = 1 if q % 2 else -1; ox, oy = px + s * w * (.5 + .7 * r.random()), py + .018 * r.random(); b = back * (.80 + .36 * r.random())
                self.d.line([self.at(px, py - .008), self.at(ox, oy + .010)], fill=tuple(int(min(255, v * b)) for v in tone) + (255,), width=int(.0075 * S * K))

    def flower(self, kind, x, lean, L):
        r = self.r; bend = lean * .8 + r.gauss(0, .12)
        while max(abs(q[0]) for q in self.line(x, lean, L, bend, 10)) > .44: L *= .94; lean *= .92; bend *= .92
        p = self.line(x, lean, L, bend, 10); self.d.line([self.at(*q) for q in p], fill=(78, 98, 48, 255), width=int(.007 * S * K)); cx, cy = p[-1]; shade = .86 + .16 * r.random()
        def dot(px, py, w, h, c, turn=0.0):
            pts = [(px + math.cos(a) * w * math.cos(turn) - math.sin(a) * h * math.sin(turn), py + math.cos(a) * w * math.sin(turn) + math.sin(a) * h * math.cos(turn)) for a in np.linspace(0, math.tau, 12, endpoint=False)]
            self.d.polygon([self.at(*q) for q in pts], fill=tuple(int(min(255, v * shade)) for v in c) + (255,))
        cols = {"white": (238, 236, 226), "yellow": (236, 190, 40), "red": (196, 48, 34), "blue": (92, 112, 196), "purple": (142, 92, 170), "clover": (206, 156, 180)}; c = cols[kind]
        if kind == "purple":
            for q in range(20): dot(cx + r.gauss(0, .011), cy - q * .0085, .011, .009, mix(c, (190, 150, 210), r.random() * .6))
        elif kind == "clover":
            for q in range(26): a = r.random() * math.tau; k = r.random() ** .5 * .024; dot(cx + math.cos(a) * k, cy + math.sin(a) * k * .9, .007, .011, mix(c, (236, 210, 220), r.random()), r.random() * 3)
        else:
            n, l, w = {"white": (13, .034, .0085), "yellow": (6, .024, .013), "red": (5, .036, .024), "blue": (10, .028, .009)}[kind]; tilt = .45 + .35 * r.random()
            for q in range(n):
                a = q / n * math.tau + r.random() * .2; dot(cx + math.cos(a) * l * .62, cy + math.sin(a) * l * .62 * tilt, l * .55, w * .8, mix(c, tuple(v * .82 for v in c), r.random() * .5 + (.3 if math.sin(a) < 0 else 0)), math.atan2(math.sin(a) * tilt, math.cos(a)))
            dot(cx, cy, .0115, .0085, {"white": (226, 178, 46), "yellow": (206, 150, 30), "red": (40, 34, 30), "blue": (60, 60, 130)}[kind])

    def done(self):
        return self.im.resize((S, S), Image.LANCZOS)


GREEN = (90, 115, 54)


def cell(name):
    kind, v = name[:-1], int(name[-1]); t = Tuft(name)
    if kind == "grass": t.turf((190, 160, 220, 150)[v], (.26, .16, .34, .20)[v], (.86, .97, .80, .90)[v], (.0135, .0125, .012, .015)[v], GREEN)
    elif kind == "tall":
        t.blades(46, .22, .58, .020, (92, 112, 56), .09, .72, .12); t.ears((15, 11, 18)[v], (116, 122, 70), (150, 138, 92)); t.blades(18, .16, .40, .020, (94, 116, 56), .10, .9, .10)
    elif kind == "seed": t.blades(52, .30, .78, .022, (108, 120, 60), .08, .80, .3); t.ears(5, (134, 130, 78), (160, 146, 98))
    else:
        r = t.r; t.blades(40, .20, .50, .024, GREEN, .08, .85); n = {"white": 9, "yellow": 11, "purple": 9, "red": 6, "blue": 8, "clover": 10}[kind] - 2 * v
        for i in range(n): s = (i + .5) / n * 2 - 1; t.flower(kind, s * .05, s * .52 + r.gauss(0, .06), .48 + .40 * r.random())
        t.blades(16, .16, .36, .024, GREEN, .08, .9)
    return t.done()


def bleed(im):
    """Colour runs on past the edges, so smaller copies get no dark or light rims."""
    from scipy.ndimage import uniform_filter
    a = np.asarray(im).astype("f4"); al = a[..., 3:] / 255; rgb, w = a[..., :3] * (al > .4), (al > .4).astype("f4"); out, have = rgb.copy(), w.copy()
    for r in (2, 5, 12, 30, 80):
        b, bw = (uniform_filter(q, (2 * r + 1, 2 * r + 1, 1)) for q in (rgb, w)); need = (have < .5) & (bw > 1e-3); out = np.where(need, b / np.maximum(bw, 1e-3), out); have = np.where(need, 1, have)
    out = np.where(have < .5, rgb.sum((0, 1)) / max(1, w.sum()), out); return Image.fromarray(np.dstack([out, a[..., 3]]).clip(0, 255).astype("u1"), "RGBA")


def cut(cells):
    """The narrowest upright shape with straight sides around each picture, for the table Cut in GrassField.cs."""
    out = []
    for c in cells:
        a = np.asarray(c)[::-1, :, 3] > 80; ys, xs = np.where(a); top = np.percentile(ys, 99.95) / S + .012; h = np.abs(xs - (S - 1) / 2) / (S / 2); y = ys / S / top; k = y <= 1; h, y = h[k], y[k]; best = None
        for b in np.arange(.3, .99, .02):
            t = max(.15, np.quantile(np.where(h <= b * (1 - y), 0, (h - b * (1 - y)) / np.maximum(y, 1e-3)), .996))
            if t < .985 and (best is None or (b + t) * top < best[0]): best = ((b + t) * top, b, t, top)
        out.append("%.2ff, %.2ff, %.2ff" % best[1:])
    return ", ".join(out)


if __name__ == "__main__":
    done = []
    W = Image.new("RGBA", (S * 4, S * 4))
    for i, k in enumerate(CELLS):
        c = bleed(cell(k)); done.append(c); W.paste(c, (i % 4 * S, i // 4 * S)); a = np.asarray(c)[..., 3] > 90; xs, ys = np.where(a.any(0))[0], np.where(a.any(1))[0]
        print(k, f"left {xs[0] / S:.2f} right {xs[-1] / S:.2f} top {1 - ys[0] / S:.2f} filled {a.mean():.2f}")
    print("Cut:", cut(done))
    W.save(sys.argv[1] + "/groundcover.png", optimize=True)
