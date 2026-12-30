"""Grows the trees, bushes and flower beds from the leaf sheet made by leaves.py.

A tree is a trunk, main limbs and rounded lobes of leaf cards, like a real crown with gaps between
its big branches. Each has a near version, a light far version ("#far") and a flat picture
("#flat") for the far distance. All share two sheets, so a whole wood is one material.

    python3 tools/art/nature.py <folder with leaves.png> <out folder> <folder with the CC0 texture sets>

Vertex data (same file format as the buildings, read by ModelLibrary.cs):
  uv = place in the sheet; layer = how much the wind moves it (0..1); spare = its own rhythm (0..1)
  colour = shade, kind of surface (0 wood and stone, 1 leaves), and for leaves how far this corner lies from the
  tuft's middle (two numbers, -1.6..1.6 m). The shader turns every tuft to the viewer, so none is ever seen from its
  edge. 0.5 as the kind: the tuft's top points outward along the normal, as on a spruce's branch.
"""
import math, os, random, struct, sys
import numpy as np

CELLS = ["oak", "maple", "linden", "birch", "apple", "poplar", "spruce", "shrub",
         "rose", "lavender", "fern", "rock", "bark_oak", "bark_birch", "bark_pine", "bark_smooth"]
V = lambda *a: np.array(a, float)
UP = V(0, 1, 0)
EVEN = {"bark_oak": (.05, .62), "bark_smooth": (.35, .80), "bark_pine": (.42, 1)}   # the part of a bark's picture that makes no bands
REACH = 1.6  # metres: the furthest a tuft's corner can lie from its middle, as in Foliage.shader


def unit(a):
    n = np.linalg.norm(a)
    return a / n if n > 1e-9 else UP.copy()


def side_of(d):
    return unit(np.cross(d, UP if abs(d[1]) < .95 else V(1, 0, 0)))


SHEET = None  # the leaf sheet, so that tufts are cut close to their leaves (empty corners cost the phone work)
FITS = {}


def fit(name):
    """The part of a cell its leaves fill: left, right, bottom, top, each 0..1."""
    if SHEET is None: return 0, 1, 0, 1
    if name not in FITS:
        from PIL import Image
        a = np.asarray(Image.open(SHEET).convert("RGBA"))[..., 3]; h, w = a.shape; u0, v0, u1, v1 = cell(name); b = a[round((1 - v1) * h):round((1 - v0) * h), round(u0 * w):round(u1 * w)] > 60
        xs, ys = np.where(b.sum(0) > 3)[0], np.where(b.sum(1) > 3)[0]; n, k = b.shape[1], b.shape[0]
        FITS[name] = max(0, xs[0] / n - .01), min(1, (xs[-1] + 1) / n + .01), max(0, 1 - (ys[-1] + 1) / k - .01), min(1, 1 - ys[0] / k + .01)
    return FITS[name]


def cell(name, inset=.012):
    i = CELLS.index(name); c, r = i % 4, i // 4
    return ((c + inset) / 4, 1 - (r + 1 - inset) / 4, (c + 1 - inset) / 4, 1 - (r + inset) / 4)


class Plant:
    def __init__(self, name):
        self.name = name; self.strip = 0; self.v, self.n, self.uv, self.la, self.sp, self.co, self.t = [], [], [], [], [], [], []
        self.centers, self.sizes = [], []  # tufts, for shade

    def vert(self, p, n, uv, wind, phase, leaf):
        self.v.append(tuple(p)); self.n.append(tuple(unit(n))); self.uv.append(uv); self.la.append(wind); self.sp.append(phase); self.co.append([1.0, leaf, .502, .502])
        return len(self.v) - 1

    def limb(self, pts, radii, sides, barkcell, height, lobes=None, turn=None):
        """A round limb. lobes: for each ring and side, how far that corner stands out (the roots of a trunk).
        turn: which strip of the bark a thin limb takes, 0 to 1. Left out, limbs share the strips among them."""
        if turn is None: self.strip += len(pts) * (sides + 1); turn = (self.strip - len(pts) * (sides + 1)) * .37 % 1
        u0, v0, u1, v1 = cell(barkcell, .02); rows = []
        # A thin twig takes a narrow strip of the bark, so the bark keeps its shape instead of stretching into rings. Limbs take
        # theirs from the evenest part of each picture: cross marks and pale resin would turn into bands round the wood.
        long_ = max(.3, np.linalg.norm(pts[-1] - pts[0]) / (len(pts) - 1)); wide = min(1, math.pi * radii[0] / long_)
        a, b = EVEN.get(barkcell, (0, 1)) if wide < .5 else (0, 1); skip = min(max(a, a + (b - wide - a) * turn), 1 - wide)
        half = sides // 2   # across the bark and back again, so there is no seam; with an odd number of sides the way back takes one step more
        for i, p in enumerate(pts):
            d = unit(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]); a = side_of(d); b = np.cross(d, a)
            vv = v0 if i % 2 == 0 else v1
            row = []
            for q in range(sides + 1):
                t = q / sides * math.tau; o = a * math.cos(t) + b * math.sin(t); u = skip + wide * (q / half if q <= half else (sides - q) / (sides - half))
                k = lobes[i][q % sides] if lobes else 1
                row.append(self.vert(p + o * radii[i] * k, o + (UP * .35 if lobes and i < 3 else 0), (u0 + (u1 - u0) * u, vv), min(1, max(0, p[1] / height)) ** 2 * .35, .5, 0))
            rows.append(row)
        for r0, r1 in zip(rows, rows[1:]):
            for q in range(sides):
                self.t += [r0[q], r0[q + 1], r1[q], r0[q + 1], r1[q + 1], r1[q]]

    def trunk(self, axis, ys, girth, sides, roots, spread, barkcell, height, seed, free=0):
        """A trunk that stands on roots: every second side runs out into the ground, the ones between stay back.
        free: how many roots go on as ridges of their own before the soil covers them."""
        r = random.Random(seed).random; out = [spread * (.70 + .60 * r()) for _ in range(roots)]; assert sides == roots * 2
        low = {-.30: 1.60, 0.0: 1.0, .12: .55, .38: .18}; ys = sorted(low) + [y for y in ys if y > .9]
        rows = [[1 + low.get(y, 0) * (out[q // 2] if q % 2 == 0 else .34) for q in range(sides)] for y in ys]
        self.limb([axis(y) if y > .1 else V(0, y, 0) for y in ys], [girth(max(0, y)) for y in ys], sides, barkcell, height, rows)
        a, b = side_of(UP), np.cross(UP, side_of(UP)); w = girth(0)
        for q in sorted(range(roots), key=lambda q: -out[q])[:free]:
            t = q * 2 / sides * math.tau + (r() - .5) * .3; o = a * math.cos(t) + b * math.sin(t); side = np.cross(UP, o) * (r() - .5) * 1.2; end = w * (2.0 + 1.3 * r() + out[q]); bend = np.cross(UP, o) * w * (r() - .5)
            self.limb([o * w * .9 + UP * w * .32, o * w * 2.0 + bend * 1.3 + UP * w * .02, o * (w * 1.9 + end) * .78 + bend * 2.2 + side * w * .8 - UP * w * .28], [w * .60, w * .42, w * .22], 4, barkcell, height)

    def soiled(self, high, low=.46):
        """The foot of the wood: earth-brown, a little mossy and in its own shade, clean again higher up."""
        for i, c in enumerate(self.co):
            if c[1]: continue
            k = 1 - min(1, max(0, self.v[i][1] + .02) / high); k *= k
            c[0] *= 1 - (1 - low) * k; c[2] = .502 - .06 * k; c[3] = .502 - .24 * k   # red and blue against green: 0.502 leaves the bark as it is

    def card(self, base, d, w, l, roll, name, lobe, crown, height, phase, fold=.18, uplift=.38, flip=False):
        """One leafy branch from its base outward, folded along the middle. lobe/crown = (centre, radius) for soft light."""
        u0, v0, u1, v1 = cell(name); d = unit(d); a = side_of(d); b = np.cross(d, a)
        across = a * math.cos(roll) + b * math.sin(roll); nrm = np.cross(d, across)
        if nrm @ (base + d * l * .5 - lobe[0]) < 0: nrm = -nrm
        if flip: u0, u1 = u1, u0
        xs = (-1, 0, 1) if fold else (-1, 1); rows = []
        for t, vv in ((0, v0), (1, v1)):
            row = []
            for x in xs:
                p = base + d * l * t + across * (w * .5 * x) - nrm * fold * w * abs(x) * (1 if fold else 0)
                n = unit(p - lobe[0]) * .55 + unit((p - crown[0]) / crown[1]) * .55 + UP * uplift + nrm * .12
                row.append(self.vert(p, n, (u0 + (u1 - u0) * (x + 1) / 2, vv), min(1, (.35 + .65 * t) * (.25 + .75 * p[1] / height)), phase, 1))
            rows.append(row)
        for i in range(len(xs) - 1):
            self.t += [rows[0][i], rows[1][i], rows[0][i + 1], rows[0][i + 1], rows[1][i], rows[1][i + 1]]
        self.centers.append(base + d * l * .55); self.sizes.append(l * .7)

    def tuft(self, at, size, roll, name, n, height, phase, outward=False, flip=False, wide=1.0):
        """A tuft of leaves that always faces the viewer: four corners in one place, told apart by their offsets."""
        u0, v0, u1, v1 = cell(name); c, s = math.cos(roll), math.sin(roll); k = len(self.v)
        l, r, b, t = fit(name)
        for fx, fy in ((l, b), (r, b), (l, t), (r, t)):
            ox, oy = (fx - .5) * size * wide * (-1 if flip else 1), (fy - .5) * size; ox, oy = ox * c - oy * s, ox * s + oy * c
            i = self.vert(at, n, (u0 + (u1 - u0) * fx, v0 + (v1 - v0) * fy), min(1, .12 + .88 * (at[1] / height) ** 1.5), phase, .5 if outward else 1)
            self.co[i][2:] = (ox / REACH / 2 + .5, oy / REACH / 2 + .5)
        self.t += [k, k + 2, k + 1, k + 1, k + 2, k + 3]
        self.centers.append(np.array(at, float)); self.sizes.append(size)

    def shade(self, reach, k, low=.40):
        """Darker inside and under the crown, light on the outside and top: counts the leaves in the way of the sky."""
        c = np.array(self.centers); v = np.array(self.v)
        if not len(c): return
        w0 = np.array(self.sizes) ** 2 if self.sizes else np.ones(len(c))
        for i in range(len(v)):
            q = v[i] + np.array([0, (self.co[i][3] - .5) * 2 * REACH * .5 if self.co[i][1] else 0, 0])
            d = c - q - np.array([0, .25 * reach, 0]); r = np.linalg.norm(d, axis=1) + 1e-6
            w = np.exp(-(r / reach) ** 2) * np.clip(.35 + d[:, 1] / r, 0, 1.2) * w0
            s = math.exp(-k * w.sum()); s = low + (1 - low) * s
            if not self.co[i][1]: s = max(.42, s) * (.80 if v[i][1] > 1 else .72 + .1 * v[i][1])
            if self.co[i][1] and len(self.sizes): s *= .80 + .40 * self.sp[i]   # no two tufts quite alike
            self.co[i][0] = min(1, s)


def sphere_dirs(n, rnd, low=-.35):
    out = []; off = rnd.random() * 9
    for i in range(n):
        y = 1 - (i + .5) / n * (1 - low); r = math.sqrt(max(0, 1 - y * y)); a = i * 2.39996 + off
        out.append(unit(V(r * math.cos(a), y, r * math.sin(a)) + V(*[(rnd.random() - .5) * .45 for _ in range(3)])))
    return out


# height, crown radius, crown bottom, trunk radius, lobes, tuft size, tufts, how upright limbs grow, tuft hang (roll), crown top shape, leaf, bark
KINDS = {
    "oak":    (10.5, 4.5, 2.7, .34, 11, 1.42, 250, .10, .5, 1.0, "oak", "bark_oak"),
    "maple":  (9.8, 3.5, 2.5, .24, 9, 1.26, 215, .30, .4, 1.1, "maple", "bark_smooth"),
    "linden": (11.2, 3.3, 2.3, .27, 10, 1.28, 225, .45, .4, 1.3, "linden", "bark_pine"),
    "birch":  (11.8, 2.5, 2.8, .15, 9, 1.16, 180, .65, .2, 1.4, "birch", "bark_birch"),
    "apple":  (4.7, 2.3, 1.3, .15, 7, .94, 130, .05, .5, .9, "apple", "bark_smooth"),
    "poplar": (14.5, 1.6, 1.5, .24, 12, 1.08, 190, .90, .3, 2.0, "poplar", "bark_pine"),
}
SHAPES = {"oak": 3, "maple": 3, "linden": 3, "birch": 3, "apple": 2, "poplar": 2, "spruce": 3}


def crown_shape(kind, shape, rnd):
    """The crown as a cloud of points: rounded lobes over an egg shape, with hollows between them."""
    H, R, bottom, tr, lobes, *_ , top, leaf, barkc = KINDS[kind]; r = rnd.random
    H *= .93 + .08 * shape; R *= 1.05 - .05 * shape; tall = H - bottom; balls = []
    for i in range(lobes):
        f = (i + .5) / lobes; y = bottom + tall * (.16 + .68 * f); a = i * 2.39996 + 4 * shape + .6 * (r() - .5)
        w = math.sin(math.pi * min(1, (.24 + .70 * f))) ** (1 / top) if f > .4 else math.sin(math.pi * (.24 + .70 * f)) ** .6
        out = R * w * ((.60 + .14 * r()) if i < lobes - 1 else .05); rad = R * (.34 + .13 * r()) * (.72 + .35 * w)
        rad = max(rad, tall * .11); balls.append((V(math.cos(a) * out, y, math.sin(a) * out), V(rad, rad * .82, rad)))
    balls.append((V(0, bottom + tall * .52, 0), V(R * .42, tall * .32, R * .42)))
    pts = []
    while len(pts) < 1500:
        c, q = balls[int(r() * len(balls))]; d = V(rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1)); d /= np.linalg.norm(d); p = c + d * q * r() ** .45
        if p[1] > bottom * .9: pts.append(p)
    return H, R, bottom, balls, np.array(pts)


def bow(a, b, first, n, rise=0.0):
    """A bent line from a to b that sets off in the direction `first`."""
    L = np.linalg.norm(b - a); c = a + unit(first) * L * .55; out = []
    for i in range(n + 1):
        t = i / n; q = a * (1 - t) ** 2 + c * 2 * t * (1 - t) + b * t * t; out.append(q + UP * rise * L * math.sin(math.pi * t))
    return out


def broadleaf(kind, shape, far):
    """Trunk, limbs to every lobe of the crown, branches from the limbs to groups of leaf tufts, and the tufts."""
    H, R, bottom, tr, _, size, count, upright, hang, _, leaf, barkc = KINDS[kind]
    rnd = random.Random(f"{kind}{shape}b"); r = rnd.random
    H, R, bottom, balls, pts = crown_shape(kind, shape, rnd); tall = H - bottom
    p = Plant(f"{kind}{shape}" + ("#far" if far else "")); mid = V(0, bottom + tall * .42, 0); round_ = V(R, tall * .62, R)
    # Where the tufts sit: spread evenly, more of them on the outside.
    rim = np.linalg.norm((pts - mid) / round_, axis=1); took = [int(rim.argmax())]; gap = np.linalg.norm(pts - pts[took[0]], axis=1)
    while len(took) < count:
        i = int((gap * (.30 + rim)).argmax()); took.append(i); gap = np.minimum(gap, np.linalg.norm(pts - pts[i], axis=1))
    # The trunk leans and bends a little; on kinds with a leader it runs on into the crown.
    lead = bottom + tall * min(.84, .30 + .62 * upright); turn = r() * 6; sway = (.10 + .10 * r()) * H / 10
    def axis(y): k = y / H; return V((math.sin(turn + k * 4) - math.sin(turn)) * sway * 1.6, y, (math.cos(turn + k * 3.4) - math.cos(turn)) * sway * 1.6)
    def girth(y): return tr * (1 - .30 * min(1, y / bottom)) * (1 if y < bottom else max(.10, 1 - .80 * (y - bottom) / (lead - bottom)))
    if far: ys = [-.3, .35, bottom * .7, lead]; p.limb([axis(y) if y > .1 else V(0, y, 0) for y in ys], [girth(max(0, y)) * (1.75 if y < 0 else 1) for y in ys], 5, barkc, H)
    else:
        ys = [bottom * .5, bottom] + [bottom + (lead - bottom) * f for f in ((.5, 1) if upright < .2 else (.35, .7, 1))]
        p.trunk(axis, ys, girth, 10, 5, 1.35 if tr > .2 else 1.15, barkc, H, f"{kind}{shape}roots", 0 if tr < .2 else 3)
    # A limb to every lobe.
    spots = pts[took]; owner = np.array([min(range(len(balls)), key=lambda i: np.linalg.norm((q - balls[i][0]) / balls[i][1])) for q in spots]); limbs = []
    for i, (c, q) in enumerate(balls):
        out = V(c[0], 0, c[2]); far_out = np.linalg.norm(out - axis(c[1]) * V(1, 0, 1))
        y0 = min(max(bottom * .84, c[1] - far_out * (.75 + .5 * upright) - .25), lead * .97); a = axis(y0); start = unit(out + V(.01, 0, 0)) + UP * (.55 + .9 * upright + .25 * r())
        thick = min(girth(y0) * .72, tr * (.20 + .30 * far_out / R)); end = c + unit(c - a) * q[0] * .30; mine = spots[owner == i]
        if len(mine): end = mine[np.linalg.norm(mine - end, axis=1).argmin()]   # ends in the middle of a leaf tuft, never in the open
        line = bow(a, end, start, 2 if far else 4); wob = V(r() - .5, (r() - .5) * .5, r() - .5) * .20 * np.linalg.norm(end - a)
        for j in range(1, len(line) - 1): line[j] = line[j] + wob * math.sin(j / (len(line) - 1) * 4.4)   # one easy swing, no sharp corners
        rad = [thick * (1 - .80 * x ** .8) for x in np.linspace(0, 1, len(line))]; limbs.append((line, rad))
        if far:
            if i < 5 and i < len(balls) - 1: p.limb(line, rad, 3, barkc, H)
            continue
        joint = a + unit(line[1] - a) * girth(y0) * .55; line_ = [a - UP * girth(y0) * .5, joint + unit(line[1] - a) * girth(y0) * .9] + line[1:]   # grows out of the trunk's own wood
        p.limb(line_, [girth(y0) * .5, min(thick * 1.3, girth(y0) * .9)] + rad[1:-1] + [.012], 6 if thick > .16 else 5 if thick > .08 else 4, barkc, H)
    # Branches from each limb to its groups of tufts.
    if not far:
        for i, (line, rad) in enumerate(limbs):
            mine = spots[owner == i]
            if len(mine) < 4: continue
            k = max(2, min(6, round(len(mine) / 5.5))); mids = mine[np.linspace(0, len(mine) - 1, k).astype(int)].copy()
            for _ in range(8):
                g = np.linalg.norm(mine[:, None] - mids[None], axis=2).argmin(1); mids = np.array([mine[g == j].mean(0) if (g == j).any() else mids[j] for j in range(k)])
            path = np.array(bow(line[0], line[-1], line[1] - line[0], 12))
            for m in mids:
                m = mine[np.linalg.norm(mine - (m + unit(m - mid) * size * .35), axis=1).argmin()]   # each twig carries a tuft
                cost = np.linalg.norm(path - m, axis=1) + 1.2 * np.maximum(0, path[:, 1] - m[1] + .1); cost[:4] = 99; j = int(cost.argmin()); t = j / 12
                on = line[min(len(line) - 1, int(t * (len(line) - 1)))] * (1 - (t * (len(line) - 1)) % 1) + line[min(len(line) - 1, int(t * (len(line) - 1)) + 1)] * ((t * (len(line) - 1)) % 1)
                L = np.linalg.norm(m - on)
                if L < .25: continue
                w = max(.014, min(.045, rad[min(len(rad) - 1, round(t * (len(rad) - 1)))] * .55)); go = unit(m - on) + unit(line[-1] - line[0]) * .7 + UP * .15
                p.limb(bow(on, m, go, 2 if L < 1.2 else 3), [w * 1.25, w * .85, w * .5, .004][:3 if L < 1.2 else 4][:-1] + [.004], 3, barkc, H)
    # The tufts; from further away fewer and larger ones.
    use = list(range(len(took))); sz = size
    if far: use = use[:round(count * .26)]; sz = size * 1.66
    alone = np.sort(np.linalg.norm(spots[:, None] - spots[None], axis=2), axis=1)[:, 3] > size * .72   # no clump hangs on its own beside the crown
    for i in np.where(alone)[0]: spots[i] = spots[i] + (balls[owner[i]][0] - spots[i]) * .38
    for i in use:
        ball = balls[owner[i]]; stray = .02 + (.16 * r() if r() < .22 else 0); at = spots[i] + (spots[i] - ball[0]) * stray + V(r() - .5, r() - .5, r() - .5) * .25
        nrm = unit(unit((at - ball[0]) / ball[1]) * .85 + unit((at - mid) / round_) * .60 + UP * .22)
        p.tuft(at, sz * (.66 + .62 * r()), (r() - .5) * 2.8 * hang, leaf, nrm, H, r(), flip=r() > .5)
    p.shade(R * .30, 15 / (len(use) * sz * sz) * (R / 3.5) ** 2, .20); p.soiled(1.1 if tr > .2 else .7)
    return p


def spruce(shape, far):
    """Whorls of hanging branches round a straight trunk, long below and short on top."""
    rnd = random.Random(f"spruce{shape}b"); r = rnd.random; H = 11.5 + 1.8 * shape; R = 2.55 + .2 * shape
    p = Plant(f"spruce{shape}" + ("#far" if far else "")); bottom = 1.35 + .3 * r(); tr = .19
    if far: p.limb([V(0, -.2, 0), V(0, .4, 0), V(0, H * .5, 0)], [tr * 1.7, tr, tr * .5], 4, "bark_oak", H)
    else: p.trunk(lambda y: V(0, y, 0), [H * .3, H * .62, H * .97], lambda y: max(.015, tr * (1 - y / (H * .97))), 10, 5, 1.2, "bark_oak", H, f"spruce{shape}roots", 2)
    y = bottom; turn = r() * 6
    while y < H * .955:
        f = (y - bottom) / (H - bottom); L = (R * (1 - f) ** .88 + .22) * (.90 + .2 * r()); n = max(3, round((3.2 if far else 6.4) * (1 - f) ** .35 + .6)); turn += 1.1 + r()
        for j in range(n):
            a = turn + j / n * math.tau + (r() - .5) * .5; out = V(math.cos(a), 0, math.sin(a)); LL = L * (.80 + .34 * r()); drop = .34 - .75 * f
            for t in ((.60,) if far or LL < .9 else (.70, .34)):
                size = (LL * (1.25 if far else .97 if t > .5 else .86) + .20) * (1 if t > .5 else .86); at = V(0, y, 0) + out * LL * t - UP * LL * t * drop
                p.tuft(at, size, (r() - .5) * .35, "spruce", unit(out + UP * (.35 + .5 * f)), H, r(), outward=True, flip=r() > .5, wide=.86)
            if not far and L > 1.3 and j % 2: p.limb([V(0, y, 0), V(0, y, 0) + out * LL * .5 - UP * LL * .5 * drop], [.028, .010], 3, "bark_oak", H)
        y += (.95 if far else .56) * (1 - .45 * f)
    for q in range(2): p.tuft(V(0, H - .55 + .25 * q, 0), 1.25 - .4 * q, 0, "spruce", UP + V(.01, 0, 0), H, .3, wide=.6)
    p.shade(1.1, .055 * (1.5 if far else 1), .30); p.soiled(.9); return p


def bush(name, leaf, w, h, n, size, far, seed):
    """A garden bush, w wide and h high. It grows out of the ground: widest near its foot, a few low shoots leaning out
    over the grass, dark and dense where the stems are, never a ball put down on the lawn."""
    rnd = random.Random(seed); r = rnd.random; p = Plant(name + ("#far" if far else "")); c = V(0, h * .40, 0)
    n = max(5, round(n * .30)) if far else n; k = 1.55 if far else 1
    lean = [(math.tau * r(), .10 + .12 * r()) for _ in range(3)]   # it grew more to some sides than to others
    for i, d in enumerate(sphere_dirs(n, rnd, -.42)):
        sz = size * k * (.82 + .36 * r()); a = math.atan2(d[2], d[0]); grown = 1 + sum(q * math.cos((j + 1) * (a - t)) for j, (t, q) in enumerate(lean))
        flat = V(d[0], 0, d[2]); flat = flat / (np.linalg.norm(flat) + 1e-6); low = min(1, max(0, (.20 - d[1]) / .5))   # the lower it sits, the less it turns in under the bush
        at = c + (d * (1 - low) + (flat + UP * d[1]) * low) * np.array([(w / 2 - sz * .30) * grown, h * .60 - sz * .22, (w / 2 - sz * .30) * grown]) * (.74 + .42 * r())
        at[1] = max(at[1], sz * (.14 + .24 * r()))
        p.tuft(at, sz, (r() - .5) * .9, leaf, unit(d + UP * (.25 + .5 * low)), h * 1.4, r(), flip=r() > .5)
    p.shade(w * .30, 2.6 / (n * size * size * k * k) * w * w, .30)
    for i, q in enumerate(p.co):   # the foot lies in the bush's own shade
        y = p.v[i][1] + (q[3] - .502) * 2 * REACH; q[0] *= .56 + .44 * min(1, max(0, y / (h * .60)))
    return p


def bed(name, leaf, w, h, n, far, seed, d=.5):
    """A clump of upright cards: lavender, ferns."""
    rnd = random.Random(seed); r = rnd.random; p = Plant(name + ("#far" if far else "")); n = 3 if far else n
    for i in range(n):
        a = i / n * math.pi + .3 * r(); b = V((r() - .5) * d, -.02, (r() - .5) * d) * (0 if far else 1)
        s = V(math.cos(a), 0, math.sin(a)); lean = V((r() - .5) * .35, 1, (r() - .5) * .35)
        u0, v0, u1, v1 = cell(leaf); vs = []
        for t, vv in ((0, v0), (1, v1)):
            for x, u in ((-1, u0), (1, u1)):
                q = b + s * x * w / 2 + lean * h * t; vs.append(p.vert(q, UP + np.array([q[0], 0, q[2]]) * .4, (u, vv), t * .5, r(), 1)); p.co[-1][0] = .62 + .38 * t; p.co[-1][2:] = (.502, .502)
        p.t += [vs[0], vs[2], vs[1], vs[1], vs[2], vs[3]]
    return p


def fern(far):
    """Fronds that rise from one root and lean out all round."""
    rnd = random.Random(6); r = rnd.random; p = Plant("fern" + ("#far" if far else "")); n = 3 if far else 8; c = V(0, .2, 0)
    for i in range(n):
        a = i * 2.39996 + r() * .5; steep = .45 + .9 * (i % 2) + .3 * r(); d = V(math.cos(a), steep, math.sin(a)); size = (.72 + .25 * r()) * (1.25 if far else 1)
        p.card(V(math.cos(a) * .05, -.03, math.sin(a) * .05), d, size * .80, size, 0, "fern", (c, V(.5, .5, .5)), (c, V(.5, .5, .5)), 1.0, r(), fold=0 if far else .16, uplift=.7, flip=r() > .5)
        for q in range(-6 if not far else -4, 0): p.co[q][0] = (.52 if p.v[q][1] < .1 else 1.0) * (.82 + .18 * r())
    return p


def rocks(folder):
    """Four mossy rocks from their scans, cut down to a few faces that keep the outline."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=folder + "/rock_moss_set_01/rock_moss_set_01.gltf")
    u0, v0, u1, v1 = cell("rock", .004); out = []
    for i, n in enumerate(("rock01", "rock03", "rock04", "rock06")):
        o = bpy.data.objects["rock_moss_set_01_" + n]
        import bmesh
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.002); bm.to_mesh(o.data); bm.free()   # one closed skin, so no cracks open up
        for far, want in ((False, 190), (True, 44)):
            c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); m = c.modifiers.new("d", "DECIMATE"); m.ratio = want / len(o.data.polygons)
            c.location = (0, 0, 0); bpy.context.view_layer.update(); me = c.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); uv = me.uv_layers[0].data
            co = np.array([v.co[:] for v in me.vertices]); nr = np.array([v.normal[:] for v in me.vertices]); mid = (co.max(0) + co.min(0)) / 2; low, high = co[:, 2].min(), co[:, 2].max()
            p = Plant(f"rock{i}" + ("#far" if far else "")); seen = {}
            for t in me.loop_triangles:
                ids = []
                for l, v in zip(t.loops, t.vertices):
                    a = uv[l].uv; key = (v, round(a[0], 4), round(a[1], 4))
                    if key not in seen:
                        q = co[v] - mid; h = (co[v][2] - low) / (high - low); nn = nr[v]
                        seen[key] = p.vert((q[0], co[v][2] - low - .22 * (high - low), q[1]), (nn[0], nn[2], nn[1]), (u0 + (u1 - u0) * min(1, max(0, a[0])), v0 + (v1 - v0) * min(1, max(0, (a[1] - 1 / 3) * 1.5))), 0, 0, 0)
                        p.co[-1][0] = .5 + .5 * min(1, h * 1.6)
                    ids.append(seen[key])
                p.t += [ids[0], ids[2], ids[1]]
            out.append(p)
    return out


def save(path, models):
    with open(path, "wb") as f:
        f.write(b"FVM1" + struct.pack("<i", len(models)))
        for m in models:
            nm = m.name.encode(); f.write(struct.pack("<i", len(nm)) + nm + struct.pack("<ii", len(m.v), len(m.t)))
            f.write(np.array(m.v, "<f4").tobytes() + np.array(m.n, "<f4").tobytes() + np.array(m.uv, "<f4").tobytes())
            f.write(np.array(list(zip(m.la, m.sp)), "<f4").tobytes() + (np.clip(np.array(m.co), 0, 1) * 255 + .5).astype("u1").tobytes() + np.array(m.t, "<u2").tobytes())


def seen(p, eye=None, way=None):
    """Corners and normals as the game's leaf shader places them for a viewer at `eye` (or far off towards `way`)."""
    v, n, co = np.array(p.v), np.array(p.n), np.array(p.co); f = np.broadcast_to(np.array(way, float), v.shape) if eye is None else np.array(eye) - v
    f = f / np.linalg.norm(f, axis=1, keepdims=True); up = np.where(co[:, 1:2] > .75, UP, n * V(1, .3, 1) - UP * .25)
    right = np.cross(up, f); right /= np.linalg.norm(right, axis=1, keepdims=True) + 1e-9; top = np.cross(f, right)
    o = np.where(co[:, 1:2] > 0, (co[:, 2:4] - .502) * 2 * REACH, 0); off = right * o[:, :1] + top * o[:, 1:2]; m = n + off * .75
    return v + off, m / np.linalg.norm(m, axis=1, keepdims=True)


# ------------------------------------------------------------------ Blender: pictures

SUN_DIR = (-.37, -.52, .77)


def scene(sheet, cut=.45):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.samples = 12; s.cycles.use_denoising = False
    s.cycles.transparent_max_bounces = 48; s.cycles.max_bounces = 3; s.render.film_transparent = True; s.view_settings.view_transform = "Standard"
    s.render.threads_mode = "FIXED"; s.render.threads = 4
    return s


def leaf_material(sheet, lit):
    import bpy
    m = bpy.data.materials.new("leaf"); m.use_nodes = True; t = m.node_tree; t.nodes.clear(); L = t.links.new
    i = t.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(sheet, check_existing=True); a = t.nodes.new("ShaderNodeAttribute"); a.attribute_name = "Shade"
    mul = t.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1
    L(i.outputs[0], mul.inputs[6]); L(a.outputs[0], mul.inputs[7])
    g = t.nodes.new("ShaderNodeMath"); g.operation = "GREATER_THAN"; g.inputs[1].default_value = .45; L(i.outputs[1], g.inputs[0])
    tp = t.nodes.new("ShaderNodeBsdfTransparent"); mix = t.nodes.new("ShaderNodeMixShader"); o = t.nodes.new("ShaderNodeOutputMaterial")
    if lit == "game":  # the same sums as the game's leaf shader, no traced light
        geo = t.nodes.new("ShaderNodeNewGeometry"); dot = t.nodes.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = SUN_DIR
        flip = t.nodes.new("ShaderNodeMapRange"); flip.inputs[3].default_value = 1; flip.inputs[4].default_value = -1; L(geo.outputs["Backfacing"], flip.inputs[0])
        nn = t.nodes.new("ShaderNodeVectorMath"); nn.operation = "SCALE"; L(geo.outputs["Normal"], nn.inputs[0]); L(flip.outputs[0], nn.inputs["Scale"]); L(nn.outputs[0], dot.inputs[0]); wrap = t.nodes.new("ShaderNodeMapRange"); wrap.inputs[1].default_value = -.35; wrap.inputs[2].default_value = 1; wrap.inputs[3].default_value = 0; wrap.inputs[4].default_value = 1.15
        L(dot.outputs["Value"], wrap.inputs[0]); sep = t.nodes.new("ShaderNodeSeparateXYZ"); L(nn.outputs[0], sep.inputs[0])
        amb = t.nodes.new("ShaderNodeMapRange"); amb.inputs[1].default_value = -1; amb.inputs[2].default_value = 1; amb.inputs[3].default_value = .35; amb.inputs[4].default_value = .70; L(sep.outputs[2], amb.inputs[0])
        su = t.nodes.new("ShaderNodeMath"); su.operation = "ADD"; L(wrap.outputs[0], su.inputs[0]); L(amb.outputs[0], su.inputs[1])
        e = t.nodes.new("ShaderNodeEmission"); L(mul.outputs[2], e.inputs[0]); L(su.outputs[0], e.inputs[1]); c = e.outputs[0]
    elif lit:
        d = t.nodes.new("ShaderNodeBsdfDiffuse"); tr = t.nodes.new("ShaderNodeBsdfTranslucent"); ms = t.nodes.new("ShaderNodeMixShader"); ms.inputs[0].default_value = .22
        L(mul.outputs[2], d.inputs[0]); L(mul.outputs[2], tr.inputs[0]); L(d.outputs[0], ms.inputs[1]); L(tr.outputs[0], ms.inputs[2]); c = ms.outputs[0]
    else:
        e = t.nodes.new("ShaderNodeEmission"); L(mul.outputs[2], e.inputs[0]); c = e.outputs[0]
    L(g.outputs[0], mix.inputs[0]); L(tp.outputs[0], mix.inputs[1]); L(c, mix.inputs[2]); L(mix.outputs[0], o.inputs[0])
    return m


def to_mesh(p, mat, corners=None):
    """Blender mesh of a plant with the game's own normals (z up)."""
    import bpy
    v = np.array(p.v if corners is None else corners)[:, [0, 2, 1]]; t = np.array(p.t).reshape(-1, 3)[:, ::-1]; me = bpy.data.meshes.new(p.name); me.from_pydata(v.tolist(), [], t.tolist())
    uv = me.uv_layers.new(name="uv"); idx = t.ravel(); uv.data.foreach_set("uv", np.array(p.uv, "f4")[idx].ravel())
    c = me.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER"); s = np.array(p.co, "f4")[idx, 0]; c.data.foreach_set("color", np.stack([s, s, s, np.ones_like(s)], 1).ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(t), bool)); me.normals_split_custom_set_from_vertices(np.array(p.n)[:, [0, 2, 1]].tolist()); me.materials.append(mat)
    return me


def flat_pictures(models, sheet, out):
    """One picture of each tree, light and shade left to the game. Returns the flat quads."""
    import bpy
    from PIL import Image
    s = scene(sheet); s.cycles.samples = 16; mat = leaf_material(sheet, False); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); s.collection.objects.link(cam); s.camera = cam
    cam.data.type = "ORTHO"; cam.rotation_euler = (math.pi / 2, 0, 0); W = Image.new("RGBA", (2048, 2048)); flats = []
    trees = [m for m in models if "#" not in m.name and m.name[:-1] in SHAPES]
    for i, m in enumerate(trees):
        o = bpy.data.objects.new(m.name, to_mesh(m, mat, seen(m, way=(0, 0, -1))[0])); s.collection.objects.link(o)
        v = seen(m, way=(0, 0, -1))[0]; h = v[:, 1].max() * 1.01; w = max(h / 2, np.abs(v[:, 0]).max() * 2.02); hh = w * 2
        cam.location = (0, -40, hh / 2); cam.data.ortho_scale = hh; s.render.resolution_x, s.render.resolution_y = 256, 512
        s.render.filepath = "/tmp/nat/flat.png"; s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"; bpy.ops.render.render(write_still=True)
        c, r = i % 8, i // 8; W.paste(Image.open("/tmp/nat/flat.png"), (c * 256, r * 512)); bpy.data.objects.remove(o)
        q = Plant(m.name + "#flat"); e = .004; u0, u1, v0, v1 = (c + e) / 8, (c + 1 - e) / 8, 1 - (r + 1) / 4, 1 - (r + e) / 4
        for x, y, u, vv in ((-1, 0, u0, v0), (1, 0, u1, v0), (-1, 1, u0, v1), (1, 1, u1, v1)): q.vert((x * w / 2, y * hh, 0), (0, 0, -1), (u, vv), y * .5, 0, 1)
        q.t = [0, 2, 1, 1, 2, 3]; flats.append(q)
    bleed(W).save(out, optimize=True); return flats


def bleed(im):
    from PIL import Image
    from scipy.ndimage import uniform_filter
    a = np.asarray(im).astype("f4"); al = a[..., 3:] / 255; w = (al > .35).astype("f4"); rgb = a[..., :3] * w; out, have = rgb.copy(), w.copy()
    for r in (2, 6, 18, 50, 120):
        b, bw = uniform_filter(rgb, (2 * r + 1, 2 * r + 1, 1)), uniform_filter(w, (2 * r + 1, 2 * r + 1, 1)); need = (have < .5) & (bw > 1e-3)
        out = np.where(need, b / np.maximum(bw, 1e-3), out); have = np.where(need, 1, have)
    return Image.fromarray(np.dstack([out, a[..., 3]]).clip(0, 255).astype("u1"), "RGBA")


def grow_all():
    out = []
    for far in (False, True):
        for k in KINDS:
            for s in range(SHAPES[k]): out.append(broadleaf(k, s, far))
        for s in range(SHAPES["spruce"]): out.append(spruce(s, far))
        out += [bush("shrub0", "shrub", 1.5, 1.2, 46, .72, far, 1), bush("shrub1", "shrub", 1.1, 1.0, 34, .62, far, 2), bush("rosebush", "rose", 1.3, 1.15, 42, .70, far, 3),
                bush("wildbush", "linden", 2.4, 1.9, 60, 1.05, far, 4), bed("lavender", "lavender", .75, .70, 5, far, 5, .35), fern(far)]
    return out


if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]; SHEET = src + "/leaves.png"; os.makedirs(dst, exist_ok=True); os.makedirs("/tmp/nat", exist_ok=True)
    models = grow_all() + rocks(os.path.dirname(os.path.abspath(sys.argv[3])) + "/models")
    for m in models: print(m.name, len(m.t) // 3, "triangles", end="; ")
    import overdraw; overdraw.check(models, SHEET)
    models += flat_pictures(models, src + "/leaves.png", dst + "/fartrees.png")
    save(dst + "/plants.bytes", models); print("\nsaved", len(models))
