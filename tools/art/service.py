"""The places for cars: garage with a lift, car wash and petrol station. Each is a shell with real openings that
stands in the town's own mesh, a "shut" piece that fills the openings while nobody is near, and an inside that is
loaded only when somebody comes (Code/Runtime/Places). Fronts face -z like every house."""
from civic import *

GREY, DARK = (0, 0, 0), (0, 0, 1)


def pane(m, a, b, y0, y1, n, posts=2, rails=1, w=0.07, layer="metal", tint=ACCENT, glass=None):
    """A shop window's frame between two points on the ground, without its glass (or with the painted one)."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    L = np.linalg.norm(b - a)
    n = unit(np.asarray(n, float))
    for i in range(posts + 1):
        x = a + d * (L * i / posts)
        m.obox(x + UP * (y0 + y1) / 2, d, UP, n, (w, y1 - y0, w), layer, tint, skip="yY")
    for i in range(rails + 1):
        y = y0 + (y1 - y0) * i / rails if rails > 1 or i in (0, rails) else y0
        m.obox((a + b) / 2 + UP * y, d, UP, n, (L + w, w, w * 1.1), layer, tint)
    if glass is not None:
        for i in range(posts):
            p, q = a + d * (L * i / posts), a + d * (L * (i + 1) / posts)
            m.poly([p + UP * y0, q + UP * y0, q + UP * y1, p + UP * y1], n, "glass", NONE, [(0.28, 0), (0.72, 0), (0.72, 1), (0.28, 1)], spare=glass)


def wall_lamp(m, c, n):
    """A small workshop lamp on an arm; it lights up in the evening."""
    c, n = np.asarray(c, float), unit(np.asarray(n, float))
    m.beam(c, c + n * 0.35 + UP * 0.12, 0.035, 0.035, "metal", ACCENT)
    if m.detail:
        return
    m.lathe(c + n * 0.42 - UP * 0.10, [(0.17, 0), (0.10, 0.10), (0.03, 0.18), (0.0001, 0.2)], 10, "metal", ACCENT)
    m.poly([c + n * 0.42 - UP * 0.095 + V(math.cos(t) * 0.13, 0, math.sin(t) * 0.13) for t in np.linspace(0, 2 * math.pi, 9)[:-1]], -UP, "paint", NONE, spare=2.0)


def tyre(m, c, axis, r=0.32, w=0.21, sides=14):
    """One black tyre with its hole."""
    c, d = np.asarray(c, float), unit(np.asarray(axis, float))
    k = 8 if m.detail else sides
    prof = [(r * 0.60, -w * 0.34), (r * 0.80, -w * 0.50), (r * 0.97, -w * 0.40), (r, 0), (r * 0.97, w * 0.40), (r * 0.80, w * 0.50), (r * 0.60, w * 0.34)]
    s1 = unit(np.cross(d, V(0, 0, 1) if abs(d[2]) < 0.9 else V(1, 0, 0)))
    s2 = np.cross(d, s1)
    ring = [s1 * math.cos(2 * math.pi * i / k) + s2 * math.sin(2 * math.pi * i / k) for i in range(k + 1)]
    for j in range(len(prof) - 1):
        (r0, a0), (r1, a1) = prof[j], prof[j + 1]
        for i in range(k):
            p = [c + ring[i] * r0 + d * a0, c + ring[i + 1] * r0 + d * a0, c + ring[i + 1] * r1 + d * a1, c + ring[i] * r1 + d * a1]
            sl = (a1 - a0, r0 - r1)
            nr = [ring[i] * sl[0] + d * sl[1], ring[i + 1] * sl[0] + d * sl[1], ring[i + 1] * sl[0] + d * sl[1], ring[i] * sl[0] + d * sl[1]]
            m.poly(p, nr[0] + nr[1], "paint", RUBBER, normals=nr)


# Paints of their own, whatever the plot's paints are: a colour is set on the corners after building (see `dye`).
RUBBER = (0.0, 0.0, 0.5)


def drum(m, x, z, tint, h=0.88):
    m.lathe(V(x, 0, z), [(0.0001, 0.0), (0.285, 0.0), (0.285, 0.02), (0.27, 0.03), (0.27, h * 0.33), (0.285, h * 0.35), (0.27, h * 0.37), (0.27, h * 0.65), (0.285, h * 0.67), (0.27, h * 0.69), (0.27, h - 0.03), (0.285, h - 0.02), (0.285, h), (0.26, h), (0.26, h - 0.015), (0.0001, h - 0.015)], 8 if m.detail else 14, "paint", tint)


def parapet(m, x0, x1, z0, z1, y, h, layer, tint, cap=0.12):
    parapet_roof(m, x0, x1, z0, z1, y, h, wall_layer=layer, wall_tint=tint)


# ---------------------------------------------------------------- the garage

GX0, GX1, GZ0, GZ1, GH = -8.6, 8.6, -5.6, 5.6, 4.7       # the workshop hall is right of GO, the office left of it
GO = -4.2
BAYS = (-1.35, 5.2 - 0.25)                                # the middle of each door
DOOR_W, DOOR_H = 4.3, 3.35


def garage():
    """An old brick workshop: two roller doors, an office beside them, a stepped gable with the name."""
    m = Model("garage")
    hall = block_walls(GO, GX1, GZ0, GZ1)
    f = hall["front"]
    doors = [(b - GO, 0.0, DOOR_W, DOOR_H) for b in BAYS]
    wall(m, f, GH, "brick", NONE, doors, base=0.5, base_layer="stone")
    s = dict(bars=(3, 3), wd=2.0, hg=1.35, y=2.1, trim=0, sill="stone", accent_frame=True)
    dress(m, hall["right"], GH, "brick", NONE, [win(m, hall["right"], u, **s) for u in (2.4, 5.6, 8.8)], base=0.5)
    dress(m, hall["back"], GH, "brick", NONE, [win(m, hall["back"], u, **s) for u in (2.6, 6.4, 10.2)], base=0.5)
    m.poly([hall["left"].at(0, 3.4), hall["left"].at(GZ1 - GZ0, 3.4), hall["left"].at(GZ1 - GZ0, GH), hall["left"].at(0, GH)], V(-1, 0, 0), "brick")
    # piers, a concrete lintel over each door, worn steel corners
    for x in (GO + 0.3, (BAYS[0] + BAYS[1]) / 2, GX1 - 0.3):
        m.box(V(x, GH / 2, GZ0 - 0.09), (0.62, GH, 0.18), "brick", NONE, skip="yYZ")
        m.box(V(x, 0.28, GZ0 - 0.12), (0.72, 0.56, 0.24), "stone", NONE, skip="yZ")
    for b in BAYS:
        m.box(V(b, DOOR_H + 0.2, GZ0 - 0.05), (DOOR_W + 0.5, 0.4, 0.16), "concrete", NONE, skip="Z")
        if not m.detail:
            for sx in (-1, 1):
                m.box(V(b + sx * (DOOR_W / 2 + 0.01), 0.55, GZ0 - 0.04), (0.10, 1.1, 0.14), "metal", ACCENT)
    # stepped gable in front of a low metal roof
    top = GH + 0.55
    m.box(V((GO + GX1) / 2, GH + 0.3, GZ0 + 0.13), (GX1 - GO, 0.6, 0.26), "brick", NONE, skip="y")
    m.box(V((GO + GX1) / 2, top + 0.42, GZ0 + 0.13), (7.6, 0.75, 0.26), "brick", NONE, skip="y")
    m.box(V((GO + GX1) / 2, top + 1.05, GZ0 + 0.13), (4.4, 0.55, 0.26), "brick", NONE, skip="y")
    for w_, y in ((GX1 - GO + 0.12, top + 0.05), (7.72, top + 0.84), (4.52, top + 1.37)):
        m.box(V((GO + GX1) / 2, y, GZ0 + 0.12), (w_, 0.09, 0.36), "stone")
    board(m, "garage", V((GO + GX1) / 2, top + 0.42, GZ0 - 0.05), V(0, 0, -1), 5.6, 0.7, 0.08)
    slab = [(GO, GH), ((GO + GX1) / 2, GH + 1.15), (GX1, GH)]
    for (xa, ya), (xb, yb) in zip(slab, slab[1:]):
        n = unit(V(-(yb - ya), xb - xa, 0))
        ex = 0.35 if xa == GO else -0.35
        A, B_ = V(xa - (0.35 if xa == GO else 0), ya - (0.03 if xa == GO else 0), 0), V(xb + (0.35 if xb == GX1 else 0), yb - (0.03 if xb == GX1 else 0), 0)
        za, zb = GZ0 + 0.26, GZ1 + 0.35
        L = np.linalg.norm(B_ - A)
        k = TILE["metal"]
        m.poly([A + V(0, 0, za), A + V(0, 0, zb), B_ + V(0, 0, zb), B_ + V(0, 0, za)], n, "metal", ROOF, [(za / k, 0), (zb / k, 0), (zb / k, L / k), (za / k, L / k)])
        m.poly([A + V(0, -0.12, zb), B_ + V(0, -0.12, zb), B_ + V(0, 0, zb), A + V(0, 0, zb)], V(0, 0, 1), "paint", ACCENT)
        if not m.detail and xa == GO:
            for z in (-2.2, 1.6):                      # roof lights in the metal
                p, q = A + (B_ - A) * 0.28 + n * 0.05, A + (B_ - A) * 0.72 + n * 0.05
                m.poly([p + V(0, 0, z - 0.6), p + V(0, 0, z + 0.6), q + V(0, 0, z + 0.6), q + V(0, 0, z - 0.6)], n, "glass", NONE, [(0.4, 0.5), (0.6, 0.5), (0.6, 0.6), (0.4, 0.6)], spare=0.0)
    m.poly([V(GO, GH, GZ1), V(GX1, GH, GZ1), V((GO + GX1) / 2, GH + 1.15, GZ1)], V(0, 0, 1), "brick")
    if not m.detail:
        for z, x in ((2.6, 6.2), (-1.4, 6.6)):              # turning vents
            m.lathe(V(x, GH + 0.45, z), [(0.16, 0), (0.16, 0.35), (0.27, 0.42), (0.30, 0.55), (0.22, 0.70), (0.0001, 0.76)], 10, "metal")

    # the office: lower, plastered, a wide window and a door
    ox = block_walls(GX0, GO, GZ0 + 1.0, GZ1 - 1.6)
    o = ox["front"]
    wall(m, o, 3.4, "plaster", WALL, [(1.35, 0.75, 2.0, 1.75), (3.45, 0.12, 1.0, 2.35)], base=0.5)
    pane(m, V(GX0 + 0.35, 0, GZ0 + 1.06), V(GX0 + 2.35, 0, GZ0 + 1.06), 0.75, 2.5, V(0, 0, -1), posts=2)
    dress(m, ox["left"], 3.4, "plaster", WALL, [win(m, ox["left"], 2.2, wd=1.6, hg=1.3, y=1.05, bars=(2, 1), trim=0.1, accent_frame=True), win(m, ox["left"], 6.2, wd=0.8, hg=0.7, y=1.7, bars=(1, 1), trim=0.1, accent_frame=True)], base=0.5)
    dress(m, ox["back"], 3.4, "plaster", WALL, [front_door(m, ox["back"], 2.2, base=0.12, glass=False)], base=0.5)
    parapet(m, GX0, GO, GZ0 + 1.0, GZ1 - 1.6, 3.4, 0.4, "plaster", WALL)
    m.box(V((GX0 + GO) / 2, 2.98, GZ0 + 0.45), (GO - GX0 + 0.1, 0.1, 1.2), "metal", ACCENT)          # a flat canopy over window and door
    if not m.detail:
        for x in (GX0 + 0.3, GO - 0.5):
            m.beam(V(x, 2.98, GZ0 + 0.02), V(x, 3.55, GZ0 + 0.99), 0.03, 0.03, "metal", ACCENT)
        board(m, "open", V(GX0 + 1.1, 2.18, GZ0 + 1.0), V(0, 0, -1), 0.72, 0.30, 0.03, frame=False)
        # a gutter pipe, a meter box, an extractor pipe, the lamps
        m.tube(V(GX1 - 0.02, 0.1, GZ0 + 0.5), V(GX1 - 0.02, GH, GZ0 + 0.5), 0.05, 0.05, 8, "metal", ACCENT)
        m.box(V(GX1 + 0.1, 1.3, GZ0 + 1.3), (0.2, 0.7, 0.5), "metal")
        m.tube(V(GX1 + 0.12, 2.0, 3.6), V(GX1 + 0.12, GH + 0.9, 3.6), 0.1, 0.1, 9, "metal", cap=True)
    for b in BAYS:
        wall_lamp(m, V(b, DOOR_H + 0.62, GZ0 - 0.02), V(0, 0, -1))
    return m


def garage_shut():
    """What fills the openings while nobody is near: roller doors down, painted glass in the office."""
    m = Model("garage_shut")
    for b in BAYS:
        roller(m, b, GZ0 + 0.16, DOOR_W, DOOR_H)
    pane(m, V(GX0 + 0.35, 0, GZ0 + 1.10), V(GX0 + 2.35, 0, GZ0 + 1.10), 0.75, 2.5, V(0, 0, -1), posts=2, glass=0.05)
    glass_door(m, V(GX0 + 3.45, 0.12, GZ0 + 1.10), 1.0, 2.35)
    return m


def roller(m, x, z, w, h, rows=9):
    """A sectional door: steel panels with a row of small windows."""
    n = 1 if m.detail else rows
    if m.detail:
        m.poly([V(x - w / 2, 0, z), V(x + w / 2, 0, z), V(x + w / 2, h, z), V(x - w / 2, h, z)], V(0, 0, -1), "paint", ACCENT)
        return
    hh = h / n
    for i in range(n):
        y = i * hh
        if i == 5:
            k = 5
            for j in range(k):
                a, b = x - w / 2 + w * j / k, x - w / 2 + w * (j + 1) / k
                m.poly([V(a + 0.07, y + 0.05, z + 0.01), V(b - 0.07, y + 0.05, z + 0.01), V(b - 0.07, y + hh - 0.05, z + 0.01), V(a + 0.07, y + hh - 0.05, z + 0.01)], V(0, 0, -1), "glass", NONE, [(0.4, 0.45), (0.6, 0.45), (0.6, 0.55), (0.4, 0.55)], spare=0.0)
                m.box(V(a + 0.035, y + hh / 2, z), (0.07, hh, 0.03), "paint", ACCENT, skip="yY")
                m.box(V(b - 0.035, y + hh / 2, z), (0.07, hh, 0.03), "paint", ACCENT, skip="yY")
            m.box(V(x, y + 0.025, z), (w, 0.05, 0.03), "paint", ACCENT)
            m.box(V(x, y + hh - 0.025, z), (w, 0.05, 0.03), "paint", ACCENT)
            continue
        m.poly([V(x - w / 2, y, z), V(x + w / 2, y, z), V(x + w / 2, y + hh * 0.5, z - 0.035), V(x - w / 2, y + hh * 0.5, z - 0.035)], V(0, 0.2, -1), "paint", ACCENT)
        m.poly([V(x - w / 2, y + hh * 0.5, z - 0.035), V(x + w / 2, y + hh * 0.5, z - 0.035), V(x + w / 2, y + hh * 0.94, z - 0.035), V(x - w / 2, y + hh * 0.94, z - 0.035)], V(0, 0, -1), "paint", ACCENT)
        m.poly([V(x - w / 2, y + hh * 0.94, z - 0.035), V(x + w / 2, y + hh * 0.94, z - 0.035), V(x + w / 2, y + hh, z), V(x - w / 2, y + hh, z)], V(0, 1, -0.4), "paint", ACCENT)
    m.poly([V(x - w / 2, 0, z + 0.03), V(x + w / 2, 0, z + 0.03), V(x + w / 2, h, z + 0.03), V(x - w / 2, h, z + 0.03)], V(0, 0, 1), "paint", ACCENT)
    m.box(V(x, 0.03, z), (w, 0.06, 0.07), "paint", RUBBER)
    m.box(V(x, 0.5, z - 0.05), (0.3, 0.05, 0.05), "metal")


def glass_door(m, c, w, h, painted=True):
    c = np.asarray(c, float)
    if painted:
        m.poly([c + V(-w / 2, 0, 0), c + V(w / 2, 0, 0), c + V(w / 2, h, 0), c + V(-w / 2, h, 0)], V(0, 0, -1), "glass", NONE, [(0.3, 0.05), (0.7, 0.05), (0.7, 1), (0.3, 1)], spare=0.05)
    if m.detail:
        return
    for x in (-1, 1):
        m.box(c + V(x * (w / 2 - 0.045), h / 2, -0.01), (0.09, h, 0.05), "metal", ACCENT, skip="yY")
    for y in (0.09, h - 0.05, h * 0.45):
        m.box(c + V(0, y, -0.01), (w, 0.18 if y < 0.1 else 0.09 if y > 1.5 else 0.05, 0.05), "metal", ACCENT)
    m.box(c + V(w / 2 - 0.13, h * 0.47, -0.06), (0.03, 0.5, 0.03), "metal")


# ---------------------------------------------------------------- the car wash

WX, WZ, WH = 6.6, 3.1, 3.9          # half length (cars drive along x), half depth, height
WDOOR = (4.1, 3.15)


def carwash():
    """A drive-through hall: brick below, tall windows to watch the brushes, a rounded blue band above."""
    m = Model("carwash")
    b = block_walls(-WX, WX, -WZ, WZ)
    big = [(u, 0.95, 2.3, 2.15) for u in (1.75, 4.85, 8.35, 11.45)]
    wall(m, b["front"], WH, "palebrick", WALL, big, base=0.6, base_layer="stone")
    for u, y, w, h in big:
        pane(m, V(-WX + u - w / 2, 0, -WZ + 0.05), V(-WX + u + w / 2, 0, -WZ + 0.05), y, y + h, V(0, 0, -1), posts=2, rails=2, w=0.06)
    dress(m, b["back"], WH, "palebrick", WALL, [win(m, b["back"], u, wd=2.0, hg=0.7, y=2.5, bars=(3, 1), trim=0, accent_frame=True) for u in (2.6, 6.6, 10.6)], base=0.6)
    for k in ("left", "right"):
        w = b[k]
        wall(m, w, WH, "palebrick", WALL, [(WZ, 0.0, WDOOR[0], WDOOR[1])], base=0.6)
        sx = -1 if k == "left" else 1
        m.box(V(sx * (WX + 0.03), WDOOR[1] + 0.2, 0), (0.14, 0.4, WDOOR[0] + 0.5), "concrete")
        board(m, "enter" if k == "left" else "exit", V(sx * (WX + 0.12), WDOOR[1] + 0.21, 0), V(sx, 0, 0), 1.0, 0.34, 0.04, frame=False)
        for z in (-1, 1):
            m.box(V(sx * (WX + 0.05), 0.55, z * (WDOOR[0] / 2 + 0.05)), (0.24, 1.1, 0.12), "metal", ACCENT)
    # the band all round and the roof behind it
    for lo, hi, t, out in ((WH - 0.02, WH + 0.78, ACCENT, 0.16), (WH + 0.78, WH + 0.90, NONE, 0.24)):
        c = V(0, (lo + hi) / 2, 0)
        X, Z = WX + out, WZ + out
        for n, w_, p in ((V(0, 0, -1), 2 * X, V(0, 0, -Z)), (V(0, 0, 1), 2 * X, V(0, 0, Z)), (V(1, 0, 0), 2 * Z, V(X, 0, 0)), (V(-1, 0, 0), 2 * Z, V(-X, 0, 0))):
            u = across(n)
            m.poly([c + p - u * w_ / 2 - UP * (hi - lo) / 2, c + p + u * w_ / 2 - UP * (hi - lo) / 2, c + p + u * w_ / 2 + UP * (hi - lo) / 2, c + p - u * w_ / 2 + UP * (hi - lo) / 2], n, "paint", t)
        m.poly([V(-X, hi, -Z), V(X, hi, -Z), V(X, hi, Z), V(-X, hi, Z)], UP, "paint", t) if t == NONE else None
        m.poly([V(-X, lo, -Z), V(X, lo, -Z), V(X, lo, Z), V(-X, lo, Z)], -UP, "paint", t) if t == ACCENT else None
    board(m, "wash", V(0, WH + 0.38, -WZ - 0.20), V(0, 0, -1), 4.6, 0.58, 0.05, frame=False)
    # the engine room behind, with the water tanks and a pipe
    r = block_walls(-2.4, 2.4, WZ, WZ + 2.2)
    dress(m, r["right"], 2.8, "palebrick", WALL, [front_door(m, r["right"], 1.1, base=0.1, wd=0.95, glass=False)], base=0.6)
    dress(m, r["left"], 2.8, "palebrick", WALL, [], base=0.6)
    dress(m, r["back"], 2.8, "palebrick", WALL, [win(m, r["back"], 2.4, wd=1.4, hg=0.6, y=1.8, bars=(3, 1), trim=0, accent_frame=True)], base=0.6)
    m.poly([V(-2.6, 2.84, WZ), V(2.6, 2.84, WZ), V(2.6, 2.74, WZ + 2.4), V(-2.6, 2.74, WZ + 2.4)], V(0, 1, 0.05), "metal", ROOF)
    for x in (3.5, 4.75):
        m.lathe(V(x, 0, WZ + 0.95), [(0.55, 0), (0.55, 1.9), (0.42, 2.12), (0.12, 2.2), (0.12, 2.3), (0.0001, 2.3)], 8 if m.detail else 16, "paint", NONE)
    if not m.detail:
        m.tube(V(3.5, 0.35, WZ + 0.95), V(2.4, 0.35, WZ + 0.95), 0.05, 0.05, 8, "metal")
        m.tube(V(4.75, 0.25, WZ + 0.95), V(3.5, 0.25, WZ + 0.95), 0.05, 0.05, 8, "metal")
    return m


def carwash_shut():
    m = Model("carwash_shut")
    for u in (1.75, 4.85, 8.35, 11.45):
        x = -WX + u
        m.poly([V(x - 1.15, 0.95, -WZ + 0.09), V(x + 1.15, 0.95, -WZ + 0.09), V(x + 1.15, 3.1, -WZ + 0.09), V(x - 1.15, 3.1, -WZ + 0.09)], V(0, 0, -1), "glass", NONE, [(0.40, 0.40), (0.62, 0.40), (0.62, 0.62), (0.40, 0.62)], spare=0.05)
    for sx in (-1, 1):                          # a dark hall seen from afar
        z = WDOOR[0] / 2
        m.poly([V(sx * (WX - 0.4), 0, -z), V(sx * (WX - 0.4), 0, z), V(sx * (WX - 0.4), WDOOR[1], z), V(sx * (WX - 0.4), WDOOR[1], -z)], V(sx, 0, 0), "paint", (0.4, 0.4, 0.9))
    return m


# ---------------------------------------------------------------- the petrol station

PX, PZ, PH = 5.6, 3.6, 3.5           # the shop: half width, half depth, height
PUMPS = (-2.65, 2.65)                # where the pumps stand under the roof, along x
CAN = (7.4, 4.3, 4.45)               # the roof over the pumps: half width, half depth, height of its underside


def petrol():
    """The shop of the station: glass front, white plaster, a red band."""
    m = Model("petrol")
    b = block_walls(-PX, PX, -PZ, PZ)
    f = b["front"]
    holes = [(2.35, 0.55, 3.7, 2.15), (5.6, 0.1, 1.7, 2.6), (8.85, 0.55, 3.7, 2.15)]
    wall(m, f, PH, "plaster", WALL, holes, base=0.5, base_layer="stone")
    for u, y, w, h in (holes[0], holes[2]):
        pane(m, V(-PX + u - w / 2, 0, -PZ + 0.05), V(-PX + u + w / 2, 0, -PZ + 0.05), y, y + h, V(0, 0, -1), posts=3, w=0.07)
    dress(m, b["left"], PH, "plaster", WALL, [win(m, b["left"], 2.0, wd=1.3, hg=1.1, y=1.3, bars=(2, 1), accent_frame=True)], base=0.5)
    dress(m, b["right"], PH, "plaster", WALL, [win(m, b["right"], 5.2, wd=1.3, hg=1.1, y=1.3, bars=(2, 1), accent_frame=True)], base=0.5)
    dress(m, b["back"], PH, "plaster", WALL, [front_door(m, b["back"], 2.2, base=0.12, glass=False), win(m, b["back"], 7.4, wd=0.9, hg=0.6, y=1.9, bars=(1, 1), accent_frame=True)], base=0.5)
    parapet(m, -PX, PX, -PZ, PZ, PH, 0.35, "plaster", WALL)
    m.box(V(0, PH + 0.10, -PZ - 0.10), (2 * PX + 0.3, 0.72, 0.34), "paint", ACCENT)
    m.box(V(0, PH - 0.32, -PZ - 0.55), (2 * PX + 0.3, 0.1, 1.2), "paint", NONE)
    for x in (-3.25, 3.25):                                 # twice, so that no pillar of the roof before it hides the name
        board(m, "station_shop", V(x, PH + 0.11, -PZ - 0.29), V(0, 0, -1), 2.6, 0.637, 0.04, frame=False)
    if not m.detail:
        m.box(V(3.2, PH + 0.42, 1.4), (1.0, 0.7, 0.8), "metal")                               # cooling on the roof
        m.lathe(V(3.2, PH + 0.77, 1.4), [(0.33, 0), (0.33, 0.05), (0.0001, 0.06)], 12, "metal", ACCENT)
        for x in (-3.4, 0, 3.4):
            m.poly([V(x - 0.16, PH - 0.375, -PZ - 0.7), V(x + 0.16, PH - 0.375, -PZ - 0.7), V(x + 0.16, PH - 0.375, -PZ - 0.4), V(x - 0.16, PH - 0.375, -PZ - 0.4)], -UP, "paint", NONE, spare=2.0)
        board(m, "open", V(-2.2, 2.2, -PZ - 0.0), V(0, 0, -1), 0.8, 0.33, 0.03, frame=False)
    return m


def petrol_shut():
    m = Model("petrol_shut")
    for u in (2.35, 8.85):
        x = -PX + u
        pane(m, V(x - 1.85, 0, -PZ + 0.10), V(x + 1.85, 0, -PZ + 0.10), 0.55, 2.7, V(0, 0, -1), posts=3, w=0.02, glass=0.05)
    for s in (-1, 1):
        glass_door(m, V(s * 0.425, 0.1, -PZ + 0.10), 0.85, 2.6)
    return m


def canopy():
    """The roof over the pumps: three columns in line with the pumps, a red and white edge, lamps underneath."""
    m = Model("canopy")
    X, Z, y = CAN
    for x in (-5.3, 0.0, 5.3):
        m.box(V(x, y / 2, 0), (0.34, y, 0.30), "paint", NONE, skip="yY")
        if not m.detail:
            m.box(V(x, 0.55, 0), (0.42, 1.1, 0.38), "paint", ACCENT, skip="y")
            m.box(V(x, 0.07, 0), (0.9, 0.14, 0.8), "concrete", NONE, skip="y")
    m.poly([V(-X, y, -Z), V(X, y, -Z), V(X, y, Z), V(-X, y, Z)], -UP, "paint", NONE)          # white, or the lamps have nothing to light
    m.poly([V(-X, y + 0.8, -Z), V(X, y + 0.8, -Z), V(X, y + 0.8, Z), V(-X, y + 0.8, Z)], UP, "metal", ROOF)
    for n, w_, p in ((V(0, 0, -1), 2 * X, V(0, 0, -Z)), (V(0, 0, 1), 2 * X, V(0, 0, Z)), (V(1, 0, 0), 2 * Z, V(X, 0, 0)), (V(-1, 0, 0), 2 * Z, V(-X, 0, 0))):
        u = across(n)
        for y0, y1, t, o in ((y - 0.03, y + 0.17, NONE, 0.012), (y + 0.17, y + 0.73, ACCENT, 0.0), (y + 0.73, y + 0.83, NONE, 0.012)):
            q = p + n * o
            m.poly([q - u * (w_ / 2 + o) + UP * y0, q + u * (w_ / 2 + o) + UP * y0, q + u * (w_ / 2 + o) + UP * y1, q - u * (w_ / 2 + o) + UP * y1], n, "paint", t)
    board(m, "petrol", V(0, y + 0.45, -Z - 0.02), V(0, 0, -1), 4.3, 0.52, 0.03, frame=False)
    if not m.detail:
        for x in (-5.4, -1.8, 1.8, 5.4):
            for z in (-2.4, 2.4):
                m.box(V(x, y - 0.03, z), (0.66, 0.06, 0.66), "paint", NONE, skip="Yy")
                m.poly([V(x - 0.28, y - 0.062, z - 0.28), V(x + 0.28, y - 0.062, z - 0.28), V(x + 0.28, y - 0.062, z + 0.28), V(x - 0.28, y - 0.062, z + 0.28)], -UP, "paint", NONE, spare=2.0)
    return m


def hoop(m, c, w, h, tint=ACCENT, r=0.045):
    """A bent steel tube that keeps cars away."""
    c = np.asarray(c, float)
    pts = [c + V(0, 0, -w / 2), c + V(0, h - 0.15, -w / 2), c + V(0, h, -w / 2 + 0.15), c + V(0, h, w / 2 - 0.15), c + V(0, h - 0.15, w / 2), c + V(0, 0, w / 2)]
    for a, b in zip(pts, pts[1:]):
        m.tube(a, b, r, r, 8, "paint", tint)


def price_board():
    """The tall sign at the road."""
    m = Model("price_board")
    for x in (-0.72, 0.72):
        m.box(V(x, 2.0, 0), (0.12, 4.0, 0.16), "metal", NONE, skip="y")
    m.box(V(0, 0.15, 0), (2.0, 0.3, 0.6), "stone", NONE, skip="y")
    m.box(V(0, 2.75, 0), (1.62, 2.55, 0.24), "paint", ACCENT)
    for s in (-1, 1):
        board(m, "prices", V(0, 2.75, s * 0.125), V(0, 0, s), 1.46, 2.42, 0.02, frame=False)
    return m


SERVICE = [garage, garage_shut, carwash, carwash_shut, petrol, petrol_shut, canopy, price_board]
