"""Friendvale's single-floor house kinds, shops and town buildings. Each is one function; add a kind by
adding a function to HOUSES or CIVIC. The front (street side) faces -z and the middle of the plot is x = 0.
Paint (walls, roof, door and shutters) is chosen per plot in the map data, so one kind has many looks."""
from kit import *

H = 3.0        # wall height above the stone base's bottom
B = 0.45       # floor height above the ground


def front_door(m, w, u, base=B, wd=1.0, hg=2.12, **k):
    o = (u, base, wd, hg)
    return o, lambda: door(m, w, o, **k)


def win(m, w, u, wd=1.15, hg=1.35, y=B + 0.85, **k):
    o = (u, y, wd, hg)
    return o, lambda: window(m, w, o, **k)


def dress(m, w, h, layer, tint, items, **k):
    """A wall with its doors and windows."""
    wall(m, w, h, layer, tint, [i[0] for i in items], **k)
    for i in items:
        i[1]()


def path_step(m, x, z, w=1.7):
    steps(m, x, z, w, B)


def cottage():
    """Small gable cottage, door in the middle under a little gabled porch, shutters."""
    m = Model("cottage")
    w = block_walls(-4.6, 4.6, -3.4, 3.6)
    s = dict(shutters=True, bars=(2, 3))
    dress(m, w["front"], H + B, "plaster", WALL, [win(m, w["front"], 2.1, box=True, **s), front_door(m, w["front"], 4.6), win(m, w["front"], 7.1, box=True, **s)])
    dress(m, w["left"], H + B, "plaster", WALL, [win(m, w["left"], 2.0, **s), win(m, w["left"], 5.0, **s)])
    dress(m, w["right"], H + B, "plaster", WALL, [win(m, w["right"], 3.5, **s)])
    dress(m, w["back"], H + B, "plaster", WALL, [win(m, w["back"], 2.4), win(m, w["back"], 6.8)])
    gable_roof(m, -4.6, 4.6, -3.4, 3.6, H + B, 0.85, "claytile", wall_layer="plaster", vent=True)
    deck(m, -1.3, 1.3, -4.9, -3.4, B - 0.05)
    gable_roof(m, -1.35, 1.35, -4.95, -3.0, B + 2.55, 0.8, "claytile", axis="z", eave=0.25, rake=0.2, gutter=False, wall_layer="siding", wall_tint=NONE, ends=(True, False), open_end=(False, True))
    for x in (-1.15, 1.15):
        post(m, x, -4.75, B - 0.05, B + 2.55)
        rail(m, (x, -4.7), (x, -3.4), B - 0.05)
    path_step(m, 0, -4.9)
    chimney(m, 2.9, 1.3, 3.6, 6.7)
    return m


def lhouse():
    """L shape: a front-facing gable wing beside a porch in the corner."""
    m = Model("lhouse")
    w = block_walls(-5.6, 5.4, -1.8, 4.6)
    g = block_walls(-5.6, -0.8, -5.4, -1.8)
    s = dict(bars=(2, 2), head=True)
    dress(m, g["front"], H + B, "siding", WALL, [win(m, g["front"], 2.4, wd=1.9, hg=1.5, bars=(3, 2), shutters=False, head=True, box=True)])
    dress(m, g["left"], H + B, "siding", WALL, [win(m, g["left"], 1.8, **s)])
    dress(m, g["right"], H + B, "siding", WALL, [win(m, g["right"], 1.8, wd=0.9, **s)])
    f = Wall(V(-0.8, 0, -1.8), V(0, 0, -1), 6.2)
    dress(m, f, H + B, "siding", WALL, [front_door(m, f, 1.4), win(m, f, 4.3, wd=1.7, bars=(3, 2), head=True)])
    dress(m, w["right"], H + B, "siding", WALL, [win(m, w["right"], 1.8, **s), win(m, w["right"], 4.8, **s)])
    dress(m, w["back"], H + B, "siding", WALL, [win(m, w["back"], 2.4, **s), win(m, w["back"], 5.6, **s), win(m, w["back"], 8.8, **s)])
    dress(m, w["left"], H + B, "siding", WALL, [win(m, w["left"], 3.0, **s)])
    gable_roof(m, -5.6, 5.4, -1.8, 4.6, H + B, 0.62, "shingle", wall_layer="siding")
    gable_roof(m, -5.6, -0.8, -5.4, 1.2, H + B, 0.75, "shingle", axis="z", wall_layer="siding", ends=(True, False), open_end=(False, True), vent=True)
    deck(m, -0.8, 5.2, -3.9, -1.8, B - 0.05)
    shed_roof(m, -0.75, 5.1, -3.8, -1.75, B + 2.5, B + 3.05, "shingle", over=0.22, thick=0.1)
    for x in (-0.6, 2.4, 5.0):
        post(m, x, -3.7, B - 0.05, B + 2.5, "round", 0.18)
    rail(m, (2.4, -3.75), (5.0, -3.75), B - 0.05)
    rail(m, (5.05, -3.75), (5.05, -1.8), B - 0.05)
    path_step(m, 0.9, -3.9, 2.6)
    chimney(m, 3.4, 3.0, 4.2, 6.9)
    return m


def bungalow():
    """Wide hip-roofed bungalow with a full-width veranda."""
    m = Model("bungalow")
    w = block_walls(-6.2, 6.2, -2.8, 4.6)
    s = dict(bars=(1, 2), hg=1.6, y=B + 0.65)
    f = w["front"]
    dress(m, f, H + B, "plaster", WALL, [win(m, f, 1.7, **s), win(m, f, 3.9, **s), front_door(m, f, 6.2, wd=1.5, double=True), win(m, f, 8.5, **s), win(m, f, 10.7, **s)])
    for k in ("left", "right"):
        dress(m, w[k], H + B, "plaster", WALL, [win(m, w[k], 2.0, **s), win(m, w[k], 5.4, **s)])
    dress(m, w["back"], H + B, "plaster", WALL, [win(m, w["back"], 2.6, **s), win(m, w["back"], 6.2, **s), win(m, w["back"], 9.8, **s)])
    hip_roof(m, -6.2, 6.2, -5.0, 4.6, H + B, 0.55, "claytile")
    deck(m, -6.2, 6.2, -5.1, -2.8, B - 0.05)
    m.beam(V(-6.2, H + B - 0.12, -4.95), V(6.2, H + B - 0.12, -4.95), 0.18, 0.26, "paint")
    for x in (-6.0, -3.6, -1.2, 1.2, 3.6, 6.0):
        post(m, x, -4.95, B - 0.05, H + B - 0.2, "round", 0.2)
    for a, b in ((-6.0, -3.6), (-3.6, -1.2), (1.2, 3.6), (3.6, 6.0)):
        rail(m, (a, -4.95), (b, -4.95), B - 0.05)
    for x in (-6.05, 6.05):
        rail(m, (x, -4.95), (x, -2.8), B - 0.05)
        m.beam(V(x, H + B - 0.12, -4.95), V(x, H + B - 0.12, -2.8), 0.18, 0.26, "paint")
    path_step(m, 0, -5.1, 2.2)
    chimney(m, -3.2, 2.6, 4.2, 6.9)
    return m


def craftsman():
    """Low front-facing gable over a deep porch with stone piers and tapered posts."""
    m = Model("craftsman")
    w = block_walls(-4.8, 4.8, -2.4, 6.4)
    s = dict(bars=(3, 2), wd=1.7, hg=1.35, head=True)
    f = w["front"]
    dress(m, f, H + B, "siding", WALL, [win(m, f, 2.0, **s), front_door(m, f, 4.8, wd=1.05), win(m, f, 7.6, **s)], corner=True)
    for k in ("left", "right"):
        dress(m, w[k], H + B, "siding", WALL, [win(m, w[k], 1.8, bars=(1, 2)), win(m, w[k], 4.6, bars=(1, 2)), win(m, w[k], 7.0, bars=(1, 2))], corner=True)
    dress(m, w["back"], H + B, "siding", WALL, [win(m, w["back"], 2.4), win(m, w["back"], 7.0)], corner=True)
    gable_roof(m, -4.8, 4.8, -2.4, 6.4, H + B, 0.42, "shingle", axis="z", eave=0.75, rake=0.6, wall_layer="siding")
    # the porch's own lower gable in front
    gable_roof(m, -4.0, 4.0, -5.2, -1.0, B + 2.55, 0.4, "shingle", axis="z", eave=0.55, rake=0.55, wall_layer="shingle", wall_tint=ACCENT, ends=(True, False), open_end=(False, True))
    m.beam(V(-4.0, B + 2.45, -4.95), V(4.0, B + 2.45, -4.95), 0.2, 0.3, "paint")
    for x in (-3.9, 3.9):
        m.beam(V(x, B + 2.45, -4.95), V(x, B + 2.45, -2.4), 0.2, 0.3, "paint")
        post(m, x * 0.96, -4.9, B - 0.05, B + 2.32, "craftsman")
    for x in (-1.35, 1.35):
        post(m, x, -4.9, B - 0.05, B + 2.32, "craftsman")
    # brackets under the wide eaves
    for x in (-4.6, -2.4, 0, 2.4, 4.6):
        y = H + B + 0.42 * (4.8 - abs(x)) - 0.12
        m.beam(V(x, y, -2.4), V(x, y, -2.95), 0.12, 0.14, "paint")
    deck(m, -4.2, 4.2, -5.2, -2.4, B - 0.05)
    for a, b in ((-3.6, -1.5), (1.5, 3.6)):
        rail(m, (a, -4.95), (b, -4.95), B - 0.05, step=0.17)
    path_step(m, 0, -5.2, 2.3)
    chimney(m, 4.95, 2.4, 0.0, 6.1, "brick", 0.6, 1.3)
    return m


def crossgable():
    """Long ridge with a central front gable and a bay window; brick."""
    m = Model("crossgable")
    w = block_walls(-6.0, 6.0, -2.6, 4.2)
    s = dict(bars=(2, 2), head=True, shutters=True)
    f = w["front"]
    dress(m, f, H + B, "brick", NONE, [win(m, f, 1.6, **s), front_door(m, f, 9.6, wd=1.05, glass=False), win(m, f, 4.0, wd=0.05, hg=0.05)][:2] + [win(m, f, 11.3, wd=0.8, bars=(1, 2))])
    for k in ("left", "right"):
        dress(m, w[k], H + B, "brick", NONE, [win(m, w[k], 1.9, **s), win(m, w[k], 5.0, **s)])
    dress(m, w["back"], H + B, "brick", NONE, [win(m, w["back"], 2.2, **s), win(m, w["back"], 6.0, **s), win(m, w["back"], 9.8, **s)])
    gable_roof(m, -6.0, 6.0, -2.6, 4.2, H + B, 0.7, "slate", wall_layer="brick", wall_tint=NONE)
    g = block_walls(-3.2, 1.6, -4.0, -2.6)
    for k in ("left", "right"):
        dress(m, g[k], H + B, "brick", NONE, [])
    # bay window on the gable
    wall(m, g["front"], H + B, "brick", NONE, [(2.4, B + 0.6, 2.9, 1.75)])
    bay(m, V(-0.8, 0, -4.0), 2.9, 0.75, B + 0.6, 1.75, "slate")
    gable_roof(m, -3.2, 1.6, -4.0, 1.0, H + B, 0.95, "slate", axis="z", wall_layer="siding", wall_tint=WALL, ends=(True, False), open_end=(False, True), vent=True)
    # a flat canopy over the door
    m.box(V(3.6, B + 2.55, -3.25), (2.4, 0.14, 1.5), "paint")
    for x in (2.6, 4.6):
        post(m, x, -3.85, B - 0.05, B + 2.5, "round", 0.16)
    deck(m, 2.3, 4.9, -4.1, -2.6, B - 0.05, "paving")
    path_step(m, 3.6, -4.1, 2.0)
    chimney(m, -5.0, 0.8, 4.0, 7.2)
    return m


def bay(m, c, w, d, y, h, roof):
    """A bay window: three-sided, standing out d from the wall whose middle is c (facing -z)."""
    x0, x1, zf = c[0] - w / 2, c[0] + w / 2, c[2]
    k = d * 0.9
    pts = [V(x0, 0, zf), V(x0 + k, 0, zf - d), V(x1 - k, 0, zf - d), V(x1, 0, zf)]
    for a, b in zip(pts, pts[1:]):
        t = unit(b - a)
        n = V(t[2], 0, -t[0])
        L = np.linalg.norm(b - a)
        ww = Wall(a, n, L)
        if np.dot(ww.u, t) < 0:
            ww = Wall(b, n, L)
        wall(m, ww, y + h + 0.25, "siding", NONE, [(L / 2, y, L - 0.2, h)], base=B)
        window(m, ww, (L / 2, y, L - 0.2, h), bars=(2 if L > 1.2 else 1, 2), sill=None, trim=0)
    top = y + h + 0.25
    peak = V(c[0], top + 0.55, zf)
    out = [V(p[0] + (p[0] - c[0]) * 0.08, top, p[2] - 0.12) for p in pts]
    out[0][2] = out[-1][2] = zf
    for a, b in zip(out, out[1:]):
        n = np.cross(b - a, peak - a)
        if n[1] < 0:
            n = -n
        m.poly([a, b, peak], n, roof, ROOF)
        m.poly([a, b, b - UP * 0.12, a - UP * 0.12], V(n[0], 0, n[2]), "paint")


def tcottage():
    """T shape with hip roofs, corner porch, tall windows."""
    m = Model("tcottage")
    w = block_walls(-6.0, 6.0, -1.0, 4.6)
    g = block_walls(-1.0, 4.0, -4.8, -1.0)
    s = dict(bars=(2, 4), wd=1.0, hg=1.75, y=B + 0.5)
    dress(m, g["front"], H + B, "plaster", WALL, [win(m, g["front"], 1.35, **s), win(m, g["front"], 3.65, **s)])
    dress(m, g["left"], H + B, "plaster", WALL, [front_door(m, g["left"], 2.2)])
    dress(m, g["right"], H + B, "plaster", WALL, [win(m, g["right"], 1.9, **s)])
    dress(m, w["left"], H + B, "plaster", WALL, [win(m, w["left"], 2.8, **s)])
    dress(m, w["right"], H + B, "plaster", WALL, [win(m, w["right"], 2.8, **s)])
    dress(m, w["back"], H + B, "plaster", WALL, [win(m, w["back"], 2.2, **s), win(m, w["back"], 6.0, **s), win(m, w["back"], 9.8, **s)])
    f1, f2 = Wall(V(-6, 0, -1), V(0, 0, -1), 5.0), Wall(V(4, 0, -1), V(0, 0, -1), 2.0)
    dress(m, f1, H + B, "plaster", WALL, [win(m, f1, 1.4, **s), win(m, f1, 3.5, **s)])
    dress(m, f2, H + B, "plaster", WALL, [])
    hip_roof(m, -6.0, 6.0, -1.0, 4.6, H + B, 0.68, "slate")
    hip_roof(m, -1.0, 4.0, -4.8, 2.0, H + B, 0.68, "slate")
    deck(m, -3.6, -1.0, -3.9, -1.0, B - 0.05, "paving")
    shed_roof(m, -3.5, -1.0, -3.8, -1.0, B + 2.4, B + 2.95, "slate", low_side="left", over=0.18, thick=0.1)
    post(m, -3.4, -3.75, B - 0.05, B + 2.42, "square")
    post(m, -3.4, -1.15, B - 0.05, B + 2.42, "square")
    steps(m, -2.3, -3.9, 1.6, B)
    chimney(m, 4.6, 2.2, 4.3, 7.1)
    return m


def ranch():
    """Long low ranch house with a garage at one end."""
    m = Model("ranch")
    w = block_walls(-7.6, 3.2, -2.6, 4.4)
    g = block_walls(3.2, 8.4, -4.2, 4.0)
    s = dict(bars=(2, 2), wd=1.3)
    f = w["front"]
    dress(m, f, H + B, "palebrick", WALL, [win(m, f, 1.8, shutters=True, **s), win(m, f, 4.6, shutters=True, **s), front_door(m, f, 7.0), win(m, f, 9.2, wd=1.9, hg=1.6, y=B + 0.6, bars=(3, 2))])
    dress(m, w["left"], H + B, "palebrick", WALL, [win(m, w["left"], 2.0, **s), win(m, w["left"], 5.0, **s)])
    b = Wall(V(8.4, 0, 4.0), V(0, 0, 1), 5.2)
    dress(m, w["back"], H + B, "palebrick", WALL, [win(m, w["back"], 2.2, **s), win(m, w["back"], 5.4, **s), win(m, w["back"], 8.6, **s)])
    dress(m, g["back"], H + B, "palebrick", WALL, [])
    dress(m, g["right"], H + B, "palebrick", WALL, [win(m, g["right"], 5.4, **s)])
    dress(m, g["left"], H + B, "palebrick", WALL, [])
    dress(m, w["right"], H + B, "palebrick", WALL, [])
    o = (2.6, 0.06, 3.5, 2.35)
    wall(m, g["front"], H + B, "palebrick", WALL, [o])
    garage_door(m, g["front"], o)
    gable_roof(m, -7.6, 3.6, -2.6, 4.4, H + B, 0.45, "shingle", eave=0.8, wall_layer="palebrick")
    gable_roof(m, 3.2, 8.4, -4.2, 4.0, H + B, 0.6, "shingle", axis="z", wall_layer="siding", vent=True)
    deck(m, -2.0, 0.8, -4.0, -2.6, B - 0.05, "paving")
    shed_roof(m, -2.0, 0.8, -3.95, -2.6, B + 2.55, B + 2.85, "shingle", over=0.12, thick=0.1)
    for x in (-1.85, 0.65):
        post(m, x, -3.8, B - 0.05, B + 2.55)
    path_step(m, -0.6, -4.0, 1.8)
    chimney(m, -4.4, 2.0, 3.9, 6.0, "palebrick")
    return m


def monopitch():
    """Modern: one tall slope, timber and plaster, big windows."""
    m = Model("monopitch")
    w = block_walls(-5.4, 2.6, -3.6, 4.4)
    f = w["front"]
    hf, hb = 4.6, 3.3
    big = dict(sill=None, trim=0.07, accent_frame=True)
    dress(m, f, hf, "wood", NONE, [win(m, f, 2.0, wd=2.6, hg=2.35, y=B + 0.05, bars=(2, 1), **big), win(m, f, 2.0, wd=2.6, hg=0.8, y=B + 2.65, bars=(2, 1), **big),
                                    win(m, f, 5.6, wd=2.6, hg=2.35, y=B + 0.05, bars=(2, 1), **big), win(m, f, 5.6, wd=2.6, hg=0.8, y=B + 2.65, bars=(2, 1), **big)], base=0.2)
    slope_wall(m, w["left"], hb, hf, "plaster", WALL, [win(m, w["left"], 2.4, wd=0.8, hg=2.0, y=B + 0.3, bars=(1, 1), **big), win(m, w["left"], 5.6, wd=1.8, hg=1.0, y=B + 1.3, bars=(2, 1), **big)])
    slope_wall(m, w["right"], hf, hb, "plaster", WALL, [win(m, w["right"], 2.6, wd=1.8, hg=1.0, y=B + 2.3, bars=(2, 1), **big)])
    dress(m, w["back"], hb, "plaster", WALL, [win(m, w["back"], 2.2, wd=1.8, hg=1.3, bars=(2, 1), **big), win(m, w["back"], 5.6, wd=1.8, hg=1.3, bars=(2, 1), **big)], base=0.2)
    shed_roof(m, -5.4, 2.6, -3.6, 4.4, hb, hf, "metal", low_side="back", over=0.7, tint=NONE)
    # lower flat-roofed entrance wing
    e = block_walls(2.6, 6.2, -2.4, 4.0)
    dress(m, e["front"], 3.0, "plaster", WALL, [front_door(m, e["front"], 1.2, wd=1.05), win(m, e["front"], 2.75, wd=0.7, hg=2.1, y=B, bars=(1, 1), **big)], base=0.2)
    dress(m, e["right"], 3.0, "plaster", WALL, [win(m, e["right"], 3.2, wd=2.2, hg=1.2, bars=(3, 1), **big)], base=0.2)
    dress(m, e["back"], 3.0, "plaster", WALL, [], base=0.2)
    parapet_roof(m, 2.6, 6.2, -2.4, 4.0, 3.0, 0.3)
    m.box(V(4.2, B + 2.5, -3.2), (3.0, 0.12, 1.7), "wood")
    post(m, 5.55, -3.9, 0, B + 2.45, "timber", 0.12)
    deck(m, 2.7, 5.7, -4.0, -2.4, B - 0.05, "paving")
    path_step(m, 3.8, -4.0, 1.7)
    deck(m, -5.4, 2.6, -5.6, -3.6, B - 0.2, "wood")
    return m


def slope_wall(m, w, h0, h1, layer, tint, items):
    """A side wall under a one-slope roof: h0 high at its start, h1 at its end."""
    lo = min(h0, h1)
    wall(m, w, lo, layer, tint, [i[0] for i in items if i[0][1] + i[0][3] < lo], base=0.2)
    for i in items:
        if i[0][1] + i[0][3] < lo:
            i[1]()
    hi = [w.at(0, lo), w.at(w.w, lo), w.at(w.w if h1 > h0 else 0, max(h0, h1))]
    m.poly(hi, w.n, layer, tint)


def flatmodern():
    """Modern flat roofs: two boxes of different height, wide glass, timber screen."""
    m = Model("flatmodern")
    big = dict(sill=None, trim=0.06, accent_frame=True)
    a = block_walls(-6.4, 0.6, -2.6, 4.4)
    b = block_walls(0.6, 6.2, -4.4, 3.4)
    dress(m, a["front"], 3.1, "plaster", WALL, [win(m, a["front"], 2.4, wd=3.6, hg=2.1, y=B, bars=(3, 1), **big), front_door(m, a["front"], 5.7, wd=1.1)], base=0.2)
    dress(m, a["left"], 3.1, "plaster", WALL, [win(m, a["left"], 3.5, wd=2.4, hg=1.1, y=B + 1.1, bars=(3, 1), **big)], base=0.2)
    dress(m, a["back"], 3.1, "plaster", WALL, [win(m, a["back"], 3.5, wd=3.2, hg=2.1, y=B, bars=(3, 1), **big)], base=0.2)
    dress(m, b["front"], 3.9, "stone", NONE, [win(m, b["front"], 2.8, wd=3.4, hg=2.0, y=B + 0.5, bars=(2, 1), **big)], base=0.2)
    dress(m, b["right"], 3.9, "plaster", WALL, [win(m, b["right"], 2.4, wd=0.7, hg=2.2, y=B + 0.4, bars=(1, 1), **big), win(m, b["right"], 5.4, wd=1.6, hg=1.0, y=B + 1.4, bars=(2, 1), **big)], base=0.2)
    dress(m, b["left"], 3.9, "plaster", WALL, [], base=0.2)
    dress(m, b["back"], 3.9, "plaster", WALL, [win(m, b["back"], 2.8, wd=2.2, hg=1.3, bars=(2, 1), **big)], base=0.2)
    parapet_roof(m, -6.4, 0.6, -2.6, 4.4, 3.1, 0.35)
    parapet_roof(m, 0.6, 6.2, -4.4, 3.4, 3.9, 0.35, wall_layer="plaster")
    m.box(V(-2.6, 3.02, -3.5), (7.4, 0.16, 2.0), "wood")
    for x in (-6.1, -4.0):
        post(m, x, -4.3, 0, 2.95, "timber", 0.12)
    for i in range(9):
        m.box(V(-0.9 + i * 0.16 - 0.1, 1.5, -4.3), (0.06, 2.95, 0.12), "wood", NONE, skip="yY")
    deck(m, -6.4, 0.6, -4.4, -2.6, B - 0.05, "paving")
    path_step(m, -2.4, -4.4, 1.8)
    return m


def stonecottage():
    """Old stone cottage: steep roof, big chimney, small dormer, low eaves."""
    m = Model("stonecottage")
    w = block_walls(-4.8, 4.8, -3.0, 3.4)
    h = 2.75
    s = dict(bars=(2, 2), wd=1.05, hg=1.1, y=B + 0.8, sill="stone")
    f = w["front"]
    dress(m, f, h + 0.25, "stone", NONE, [win(m, f, 1.7, **s), front_door(m, f, 4.2, glass=False, hg=2.05), win(m, f, 7.4, box=True, **s)], base=0)
    dress(m, w["left"], h + 0.25, "stone", NONE, [win(m, w["left"], 3.2, **s)], base=0)
    dress(m, w["right"], h + 0.25, "stone", NONE, [], base=0)
    dress(m, w["back"], h + 0.25, "stone", NONE, [win(m, w["back"], 2.2, **s), win(m, w["back"], 7.0, **s)], base=0)
    gable_roof(m, -4.8, 4.8, -3.0, 3.4, h + 0.25, 1.15, "slate", eave=0.45, rake=0.3, wall_layer="stone", wall_tint=NONE)
    # a dormer: attic window in the front slope
    for x in (2.4,):
        dz = -2.0
        d = block_walls(x - 0.75, x + 0.75, dz, 0.2, 4.0)
        dress(m, d["front"], 1.15, "plaster", WALL, [((0.75, 0.2, 0.85, 0.85), lambda: window(m, d["front"], (0.75, 0.2, 0.85, 0.85), bars=(2, 2), sill=None, trim=0.08))], base=0)
        for k in ("left", "right"):
            dress(m, d[k], 1.15, "plaster", WALL, [], base=0)
        gable_roof(m, x - 0.75, x + 0.75, dz, 0.6, 5.15, 0.9, "slate", axis="z", eave=0.2, rake=0.18, gutter=False, wall_layer="plaster", ends=(True, False), open_end=(False, True))
    chimney(m, 4.75, 0.2, 0, 8.0, "stone", 0.9, 1.5)
    m.box(V(-0.6, B + 2.35, -3.4), (1.9, 0.1, 0.95), "slate", ROOF)
    for x in (-1.4, 0.2):
        m.beam(V(x, B + 1.75, -3.05), V(x, B + 2.3, -3.65), 0.09, 0.09, "wood")
    steps(m, -0.6, -3.0, 1.7, B)
    return m


def gablefront():
    """Narrow front-gable house, full-width porch, tall and simple."""
    m = Model("gablefront")
    w = block_walls(-3.3, 3.3, -3.2, 7.0)
    s = dict(bars=(2, 2), wd=1.0, hg=1.6, y=B + 0.6)
    f = w["front"]
    dress(m, f, H + B, "siding", WALL, [win(m, f, 1.5, shutters=False, head=True, **s), front_door(m, f, 4.6, transom=True)], corner=True)
    for k in ("left", "right"):
        dress(m, w[k], H + B, "siding", WALL, [win(m, w[k], u, **s) for u in (1.8, 5.0, 8.2)], corner=True)
    dress(m, w["back"], H + B, "siding", WALL, [win(m, w["back"], 3.3, **s)], corner=True)
    gable_roof(m, -3.3, 3.3, -3.2, 7.0, H + B, 0.95, "shingle", axis="z", wall_layer="siding")
    # round attic vent and porch
    m.tube(V(0, H + B + 1.25, -3.22), V(0, H + B + 1.25, -3.3), 0.42, 0.42, 14, "paint", cap=True)
    m.tube(V(0, H + B + 1.25, -3.3), V(0, H + B + 1.25, -3.32), 0.3, 0.3, 14, "wood", cap=True)
    deck(m, -3.3, 3.3, -5.2, -3.2, B - 0.05)
    hh = B + 2.5
    m.beam(V(-3.3, hh - 0.08, -5.05), V(3.3, hh - 0.08, -5.05), 0.16, 0.22, "paint")
    shed_roof(m, -3.3, 3.3, -5.1, -3.2, hh, hh + 0.6, "shingle", over=0.25, thick=0.1)
    for x in (-3.15, -0.2, 2.0, 3.15):
        post(m, x, -5.05, B - 0.05, hh - 0.1)
    rail(m, (-3.15, -5.05), (-0.2, -5.05), B - 0.05)
    for x in (-3.2, 3.2):
        rail(m, (x, -5.05), (x, -3.2), B - 0.05)
    path_step(m, 1.0, -5.2, 1.9)
    chimney(m, -1.6, 3.4, 5.2, 7.7)
    return m


def ushape():
    """Two gable wings around a small front court."""
    m = Model("ushape")
    w = block_walls(-6.6, 6.6, 0.2, 5.0)
    s = dict(bars=(2, 3), head=True)
    l, r = block_walls(-6.6, -2.6, -4.6, 0.2), block_walls(2.6, 6.6, -4.6, 0.2)
    for g in (l, r):
        dress(m, g["front"], H + B, "plaster", WALL, [win(m, g["front"], 2.0, wd=1.5, hg=1.5, bars=(2, 3), shutters=True)])
        dress(m, g["left"], H + B, "plaster", WALL, [win(m, g["left"], 2.4, **s)])
        dress(m, g["right"], H + B, "plaster", WALL, [win(m, g["right"], 2.4, **s)])
    c = Wall(V(-2.6, 0, 0.2), V(0, 0, -1), 5.2)
    dress(m, c, H + B, "plaster", WALL, [win(m, c, 0.95, wd=0.8, **s), front_door(m, c, 2.6, wd=1.5, double=True), win(m, c, 4.25, wd=0.8, **s)])
    for k in ("left", "right"):
        dress(m, w[k], H + B, "plaster", WALL, [win(m, w[k], 2.4, **s)])
    dress(m, w["back"], H + B, "plaster", WALL, [win(m, w["back"], u, **s) for u in (2.4, 5.2, 8.0, 10.8)])
    gable_roof(m, -6.6, 6.6, 0.2, 5.0, H + B, 0.8, "claytile", wall_layer="plaster")
    for x0, x1 in ((-6.6, -2.6), (2.6, 6.6)):
        gable_roof(m, x0, x1, -4.6, 2.6, H + B, 0.8, "claytile", axis="z", wall_layer="plaster", ends=(True, False), open_end=(False, True), vent=True)
    deck(m, -2.6, 2.6, -1.8, 0.2, B - 0.05, "paving")
    shed_roof(m, -2.6, 2.6, -1.7, 0.2, B + 2.5, B + 2.95, "claytile", over=0.1, thick=0.1)
    for x in (-1.2, 1.2):
        post(m, x, -1.6, B - 0.05, B + 2.5, "round", 0.18)
    path_step(m, 0, -1.8, 2.2)
    chimney(m, 0.9, 3.6, 4.6, 7.2)
    return m


def gambrel():
    """Barn-style cottage: brick below, board gable, wide dormer-less roof with a kick, side porch."""
    m = Model("gambrel")
    w = block_walls(-4.4, 4.4, -3.8, 4.2)
    s = dict(bars=(2, 2), shutters=True)
    f = w["front"]
    dress(m, f, 2.9 + B, "brick", NONE, [win(m, f, 2.0, box=True, **s), front_door(m, f, 4.4, glass=True), win(m, f, 6.8, box=True, **s)])
    for k in ("left", "right"):
        dress(m, w[k], 2.9 + B, "brick", NONE, [win(m, w[k], 2.0, bars=(2, 2)), win(m, w[k], 5.8, bars=(2, 2))])
    dress(m, w["back"], 2.9 + B, "brick", NONE, [win(m, w["back"], 2.4), win(m, w["back"], 6.4)])
    y = 2.9 + B
    # Steep from the knee down onto the top of the side walls, then a short, flatter kick that makes the eaves.
    prof = [(-5.05, y - 0.27), (-4.42, y + 0.03), (-3.5, y + 1.75), (0, y + 3.0), (3.5, y + 1.75), (4.42, y + 0.03), (5.05, y - 0.27)]
    z0, z1 = -4.3, 4.6
    for (xa, ya), (xb, yb) in zip(prof, prof[1:]):
        n = V(-(yb - ya), xb - xa, 0)
        n = unit(n if n[1] > 0 else -n)
        a = [V(xa, ya, z0), V(xb, yb, z0), V(xb, yb, z1), V(xa, ya, z1)]
        m.poly([p + n * THICK for p in a], n, "shingle", ROOF, origin=a[0] if xa < 0 else a[1])
        m.poly(a, -n, "paint")
        for z, d in ((z0, -1), (z1, 1)):
            go = unit(V(xb - xa, yb - ya, 0)) * 0.05   # the boards run into each other at every bend
            m.beam(V(xa, ya, z) + n * 0.03 - go, V(xb, yb, z) + n * 0.03 + go, 0.06, 0.26, "paint", NONE, up=n)
    for z, d in ((-3.8, -1), (4.2, 1)):
        m.poly([V(-4.4, y, z), V(-3.48, y + 1.74, z), V(0, y + 2.98, z), V(3.48, y + 1.74, z), V(4.4, y, z)], V(0, 0, d), "siding", WALL)
        m.box(V(0, y + 0.02, z + d * 0.04), (8.8, 0.2, 0.08), "paint")
    a = Wall(V(-4.4, y, -3.8), V(0, 0, -1), 8.8)
    m.obox(a.at(4.4, 1.15, 0.0), a.u, UP, a.n, (1.5, 1.3, 0.06), "paint", NONE, skip="z")
    window(m, Wall(V(-4.4, y, -3.92), V(0, 0, -1), 8.8), (4.4, 0.6, 1.1, 1.1), bars=(2, 2), sill=None, trim=0)
    deck(m, -1.4, 1.4, -5.2, -3.8, B - 0.05, "paving")
    m.box(V(0, B + 2.5, -4.55), (2.6, 0.12, 1.5), "shingle", ROOF)
    for x in (-1.15, 1.15):
        post(m, x, -5.1, B - 0.05, B + 2.45)
    path_step(m, 0, -5.2, 1.9)
    chimney(m, 1.6, 1.5, 6.0, 8.0)
    return m


HOUSES = [cottage, lhouse, bungalow, craftsman, crossgable, tcottage, ranch, monopitch, flatmodern, stonecottage, gablefront, ushape, gambrel]


def build(fn, rays=48, detail=0):
    Model.detail = detail
    m = fn().bake(rays).weld()
    Model.detail = 0
    return m


if __name__ == "__main__":
    import time
    for f in HOUSES:
        t = time.time()
        m, far = build(f), build(f, 16, 1)
        lo, hi = m.size()
        print(f"{m.name:14s} {m.tris:5d} tris {len(m.v):5d} corners, far {far.tris:4d} tris  {hi[0]-lo[0]:.1f} x {hi[2]-lo[2]:.1f} x {hi[1]:.1f} m  {time.time()-t:.1f}s")
