"""Shops and town buildings (single floor), and the street and garden pieces."""
from houses import *
from pack_layers import SIGNS, signs

signs()  # fills SIGNS with where each board sits in the signs layer


def board(m, name, c, n, w, h=None, depth=0.06, frame=True, tint=NONE):
    """A lettered board centred at c facing n."""
    col, row, cw, ch = SIGNS[name]
    h = h or w * (ch / 16) / (cw / 8)
    n = unit(np.asarray(n, float))
    u = across(n)
    c = np.asarray(c, float)
    if frame:
        m.obox(c, u, UP, n, (w + 0.12, h + 0.12, depth), "paint", ACCENT if tint == NONE else tint, skip="z")
    f = c + n * (depth / 2 + 0.012)
    e = 0.004
    u0, u1, v0, v1 = col / 8 + e, (col + cw) / 8 - e, 1 - (row + ch) / 16 + e, 1 - row / 16 - e
    m.poly([f - u * w / 2 - UP * h / 2, f + u * w / 2 - UP * h / 2, f + u * w / 2 + UP * h / 2, f - u * w / 2 + UP * h / 2], n, "signs", NONE,
           [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def awning(m, x0, x1, y, z, out=1.25, drop=0.5, stripes=True):
    n = max(3, round((x1 - x0) / 0.42)) if stripes and not m.detail else 1
    nrm = unit(V(0, out, -drop))
    for i in range(n):
        a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
        t = ACCENT if i % 2 == 0 else NONE
        p = [V(a, y - drop, z - out), V(b, y - drop, z - out), V(b, y, z), V(a, y, z)]
        m.poly(p, nrm, "paint", t)
        m.poly([q - UP * 0.02 for q in p], -nrm, "paint", t)
        m.poly([V(a, y - drop - 0.22, z - out), V(b, y - drop - 0.22, z - out), V(b, y - drop, z - out), V(a, y - drop, z - out)], V(0, 0, -1), "paint", t)
    for x, d in ((x0, -1), (x1, 1)):
        m.poly([V(x, y - drop, z - out), V(x, y, z), V(x, y - drop, z)], V(d, 0, 0), "paint", ACCENT)


def shop(name, sign, wall_layer="brick", wall_tint=NONE, top="parapet", w=11.0, d=9.5, roof="slate", canopy=True, base="stone"):
    m = Model(name)
    x0, x1, z0, z1 = -w / 2, w / 2, -d / 2, d / 2
    b = block_walls(x0, x1, z0, z1)
    h = 3.9
    f = b["front"]
    big = dict(bars=(3, 1), sill="paint", trim=0.12, accent_frame=True)
    side = w * 0.5 - 1.9
    items = [win(m, f, 0.75 + side / 2, wd=side, hg=2.15, y=0.75, **big), front_door(m, f, w / 2, base=0.12, wd=1.5, hg=2.5, double=True, style="shop"),
             win(m, f, w - 0.75 - side / 2, wd=side, hg=2.15, y=0.75, **big)]
    dress(m, f, h, wall_layer, wall_tint, items, base=0.55, base_layer=base)
    s = dict(bars=(2, 2), wd=1.2, hg=1.4, y=1.3)
    for k in ("left", "right"):
        dress(m, b[k], h, wall_layer, wall_tint, [win(m, b[k], 2.4, wd=2.0, hg=2.0, y=0.9, bars=(2, 1), accent_frame=True), win(m, b[k], 6.8, **s)], base=0.55, base_layer=base)
    dress(m, b["back"], h, wall_layer, wall_tint, [win(m, b["back"], 2.4, **s), front_door(m, b["back"], 5.5, base=0.12, glass=False), win(m, b["back"], 8.6, **s)], base=0.55, base_layer=base)
    # shopfront: pilasters, a long board with the name, a cornice
    for x in (x0 + 0.22, -1.15, 1.15, x1 - 0.22):
        m.box(V(x, 1.6, z0 - 0.05), (0.26, 3.2, 0.12), "paint", ACCENT, skip="yYZ")
    m.box(V(0, 3.45, z0 - 0.08), (w - 0.1, 0.62, 0.16), "paint", ACCENT, skip="Z")
    board(m, sign, V(0, 3.45, z0 - 0.19), V(0, 0, -1), 4.6, 0.52, 0.04, frame=False)
    m.box(V(0, 3.82, z0 - 0.16), (w + 0.1, 0.12, 0.34), "paint")
    if canopy:
        awning(m, x0 + 0.5, -1.3, 3.1, z0 - 0.02)
        awning(m, 1.3, x1 - 0.5, 3.1, z0 - 0.02)
    if top == "parapet":
        parapet_roof(m, x0, x1, z0, z1, h, 0.75, wall_layer=wall_layer, wall_tint=wall_tint)
        m.box(V(0, h + 1.05, z0 + 0.1), (w * 0.42, 0.7, 0.24), wall_layer, wall_tint, skip="y")
        m.box(V(0, h + 1.44, z0 + 0.1), (w * 0.42 + 0.2, 0.12, 0.4), "paint")
    elif top == "gable":
        gable_roof(m, x0, x1, z0, z1, h, 0.75, roof, axis="z", eave=0.45, rake=0.35, wall_layer="siding", wall_tint=WALL, vent=True)
    elif top == "side":
        gable_roof(m, x0, x1, z0, z1, h, 0.62, roof, eave=0.5, rake=0.35, wall_layer=wall_layer, wall_tint=wall_tint)
    else:
        hip_roof(m, x0, x1, z0, z1, h, 0.55, roof)
    return m


def townhall():
    """Town hall: long front with columns, a pediment and a small clock turret. One floor, grand."""
    m = Model("townhall")
    h = 4.9
    b = block_walls(-12, 12, -4.5, 5.5)
    s = dict(bars=(2, 4), wd=1.25, hg=2.6, y=1.25, head=True)
    f = b["front"]
    dress(m, f, h, "palebrick", WALL, [win(m, f, u, **s) for u in (2.0, 4.8, 7.4)] + [front_door(m, f, 12, base=0.75, wd=1.9, hg=2.9, double=True)] + [win(m, f, u, **s) for u in (16.6, 19.2, 22.0)], base=0.75, corner=True)
    for k in ("left", "right"):
        dress(m, b[k], h, "palebrick", WALL, [win(m, b[k], u, **s) for u in (2.4, 5.0, 7.6)], base=0.75, corner=True)
    dress(m, b["back"], h, "palebrick", WALL, [win(m, b["back"], u, **s) for u in (2.4, 6.4, 10.4, 14.4, 18.4, 21.8)], base=0.75, corner=True)
    hip_roof(m, -12, 12, -4.5, 5.5, h, 0.5, "slate", over=0.6)
    # portico
    deck(m, -4.2, 4.2, -7.6, -4.5, 0.75, "paving")
    steps(m, 0, -7.6, 7.0, 0.75, 5)
    for x in (-3.8, -1.45, 1.45, 3.8):
        m.lathe(V(x, 0.75, -7.1), [(0.36, 0), (0.36, 0.16), (0.27, 0.26), (0.26, 2.0), (0.22, 3.7), (0.33, 3.85), (0.33, 3.98)], 6 if m.detail else 12, "paint")
    m.box(V(0, 4.95, -5.95), (8.6, 0.5, 2.9), "paint", NONE, skip="Z")
    gable_roof(m, -4.2, 4.2, -7.3, -1.0, 5.2, 0.42, "slate", axis="z", eave=0.25, rake=0.25, gutter=False, wall_layer="plaster", wall_tint=NONE, ends=(True, False), open_end=(False, True))
    board(m, "hall", V(0, 4.95, -7.43), V(0, 0, -1), 3.6, 0.42, 0.04, frame=False)
    # clock turret on the ridge
    m.box(V(0, 7.9, 0.5), (2.3, 2.4, 2.3), "palebrick", WALL, skip="yY")
    m.box(V(0, 9.16, 0.5), (2.7, 0.16, 2.7), "paint")
    for n in (V(0, 0, -1), V(0, 0, 1), V(1, 0, 0), V(-1, 0, 0)):
        c = V(0, 8.35, 0.5) + n * 1.16
        col, row, cw, ch = SIGNS["clock"]
        u = across(n)
        m.poly([c - u * 0.72 - UP * 0.72, c + u * 0.72 - UP * 0.72, c + u * 0.72 + UP * 0.72, c - u * 0.72 + UP * 0.72], n, "signs", NONE,
               [(col / 8, 1 - (row + ch) / 16), ((col + cw) / 8, 1 - (row + ch) / 16), ((col + cw) / 8, 1 - row / 16), (col / 8, 1 - row / 16)])
    m.lathe(V(0, 9.24, 0.5), [(0.95, 0), (0.95, 1.2)], 4 if m.detail else 8, "paint")
    m.lathe(V(0, 10.44, 0.5), [(1.3, 0), (0.95, 0.5), (0.35, 1.25), (0.06, 1.6), (0.05, 2.5)], 4 if m.detail else 10, "metal", ROOF)
    return m


def school():
    """Village school: a long low building with a gabled entrance hall."""
    m = Model("school")
    b = block_walls(-13, 13, -4.2, 4.2)
    h = 3.7
    s = dict(bars=(3, 3), wd=2.2, hg=1.9, y=1.1, head=True)
    f = b["front"]
    dress(m, f, h, "brick", NONE, [win(m, f, u, **s) for u in (2.0, 5.0, 8.0, 18.0, 21.0, 24.0)])
    for k in ("left", "right"):
        dress(m, b[k], h, "brick", NONE, [win(m, b[k], u, **s) for u in (2.4, 6.0)])
    dress(m, b["back"], h, "brick", NONE, [win(m, b["back"], u, **s) for u in (2.4, 6.2, 10.0, 16.0, 19.8, 23.6)])
    gable_roof(m, -13, 13, -4.2, 4.2, h, 0.6, "claytile", wall_layer="brick", wall_tint=NONE, vent=True)
    g = block_walls(-3.4, 3.4, -6.4, -4.2)
    dress(m, g["front"], h, "siding", WALL, [front_door(m, g["front"], 3.4, wd=1.9, hg=2.4, double=True), win(m, g["front"], 1.2, wd=0.8, bars=(1, 3), hg=1.9, y=0.9), win(m, g["front"], 5.6, wd=0.8, bars=(1, 3), hg=1.9, y=0.9)])
    for k in ("left", "right"):
        dress(m, g[k], h, "siding", WALL, [])
    gable_roof(m, -3.4, 3.4, -6.4, 0.0, h, 0.9, "claytile", axis="z", wall_layer="siding", ends=(True, False), open_end=(False, True))
    board(m, "school", V(0, h + 0.5, -6.45), V(0, 0, -1), 4.6, 0.5)
    c = V(0, h + 1.75, -6.42)
    if not m.detail:
        m.tube(c, c + V(0, 0, -0.08), 0.5, 0.5, 14, "paint", cap=True)
    path_step(m, 0, -6.4, 2.6)
    # bell cote
    m.box(V(0, 7.0, 0), (1.3, 1.5, 1.3), "siding", WALL, skip="yY")
    m.lathe(V(0, 7.75, 0), [(1.1, 0), (0.05, 1.3), (0.04, 2.0)], 4, "claytile", ROOF)
    return m


SHOPS = [
    lambda: shop("shop_bakery", "bakery", "brick", NONE, "parapet"),
    lambda: shop("shop_cafe", "cafe", "plaster", WALL, "hip", roof="claytile"),
    lambda: shop("shop_market", "market", "palebrick", WALL, "parapet", w=14.0),
    lambda: shop("shop_florist", "florist", "siding", WALL, "gable", roof="shingle", w=9.6),
    lambda: shop("shop_books", "books", "brick", NONE, "side"),
    lambda: shop("shop_post", "post", "brick", NONE, "hip", canopy=False),
    lambda: shop("shop_clinic", "clinic", "plaster", WALL, "parapet", canopy=False, w=12.0),
    lambda: shop("shop_toys", "toys", "siding", WALL, "gable", roof="claytile", w=10.0),
    lambda: shop("shop_barber", "barber", "plaster", WALL, "side", roof="shingle", w=9.6),
    lambda: shop("shop_tools", "tools", "palebrick", WALL, "gable", roof="shingle", w=12.0),
]
CIVIC = [townhall, school]


# ---------------------------------------------------------------- street pieces

def lamp():
    """Street light: slim post with a lantern."""
    m = Model("lamp")
    m.lathe(V(0, 0, 0), [(0.17, 0), (0.17, 0.12), (0.1, 0.3), (0.075, 0.9), (0.06, 1.0), (0.045, 3.6)], 6 if m.detail else 9, "metal", ACCENT)
    if m.detail:
        m.box(V(0, 3.95, 0), (0.34, 0.55, 0.34), "paint", NONE, spare=2.0)
        return m
    m.box(V(0, 3.62, 0), (0.3, 0.06, 0.3), "metal", ACCENT)
    a, b = 0.13, 0.2
    for d, s in ((V(1, 0, 0), V(0, 0, 1)), (V(-1, 0, 0), V(0, 0, 1)), (V(0, 0, 1), V(1, 0, 0)), (V(0, 0, -1), V(1, 0, 0))):
        m.poly([V(0, 3.65, 0) + d * a - s * a, V(0, 3.65, 0) + d * a + s * a, V(0, 4.1, 0) + d * b + s * b, V(0, 4.1, 0) + d * b - s * b], d, "paint", NONE, spare=2.0)
        for t in (-1, 1):
            m.beam(V(0, 3.65, 0) + d * a + s * a * t, V(0, 4.1, 0) + d * b + s * b * t, 0.03, 0.03, "metal", ACCENT)
    m.lathe(V(0, 4.1, 0), [(0.33, 0), (0.12, 0.2), (0.04, 0.26), (0.03, 0.38)], 4, "metal", ACCENT)
    return m


def tall_lamp():
    """Road light for the main road and the flyover: a tall mast with an arm."""
    m = Model("tall_lamp")
    m.tube(V(0, 0, 0), V(0, 6.6, 0), 0.1, 0.06, 6 if m.detail else 8, "metal")
    m.box(V(0, 0.2, 0), (0.3, 0.4, 0.3), "metal", NONE, skip="y")
    m.beam(V(0, 6.5, 0), V(0, 7.0, -1.7), 0.08, 0.08, "metal")
    m.box(V(0, 7.0, -1.95), (0.26, 0.1, 0.7), "metal")
    m.poly([V(-0.1, 6.94, -2.25), V(0.1, 6.94, -2.25), V(0.1, 6.94, -1.7), V(-0.1, 6.94, -1.7)], V(0, -1, 0), "paint", NONE, spare=2.0)
    return m


def power_pole():
    """An old wooden power pole: a tarred foot, a cross-arm with insulators, a transformer and the box that a man reads."""
    m = Model("power_pole"); k = 6 if m.detail else 9
    m.lathe(V(0, 0, 0), [(0.155, -0.1), (0.15, 0.5), (0.14, 1.6), (0.105, 7.6), (0.02, 7.68)], k, "planks", WALL)
    m.box(V(0, 6.8, 0.10), (2.0, 0.12, 0.10), "planks", WALL)
    if m.detail: return m
    for x in (-0.55, 0.55):
        m.beam(V(x, 6.75, 0.12), V(0, 6.2, 0.10), 0.05, 0.03, "metal", NONE)
    for x in (-0.85, 0.32, 0.85):
        m.lathe(V(x, 6.86, 0.10), [(0.03, 0), (0.055, 0.03), (0.035, 0.07), (0.055, 0.10), (0.03, 0.16), (0.0, 0.19)], 6, "paint", NONE)
    m.tube(V(0.0, 5.0, -0.32), V(0.0, 5.85, -0.32), 0.21, 0.21, 9, "metal", NONE, cap=True)
    m.lathe(V(0.0, 5.85, -0.32), [(0.22, 0), (0.20, 0.04), (0.0, 0.07)], 9, "metal", NONE)
    for y in (5.15, 5.7):
        m.box(V(0, y, -0.12), (0.10, 0.06, 0.20), "metal", ACCENT)
    m.box(V(0.0, 1.45, 0.19), (0.24, 0.36, 0.13), "metal", NONE)
    m.tube(V(0.09, 1.6, 0.15), V(0.07, 6.2, 0.11), 0.018, 0.018, 4, "metal", ACCENT)
    m.poly([V(-0.09, 2.15, 0.152), V(0.09, 2.15, 0.152), V(0.09, 2.35, 0.148), V(-0.09, 2.35, 0.148)], V(0, 0, 1), "paint", NONE)
    return m


def washing():
    """A washing line between two posts, with sheets, towels, shirts and trousers on it."""
    m = Model("washing")
    for x in (-2.7, 2.7):
        m.beam(V(x, -0.1, 0), V(x, 2.05, 0), 0.08, 0.08, "planks", WALL)
        m.beam(V(x, 2.0, -0.55), V(x, 2.0, 0.55), 0.07, 0.07, "planks", WALL)
    line = lambda x, z: V(x, 2.0 - 0.16 * (1 - (x / 2.7) ** 2), z)
    if not m.detail:
        for z in (-0.45, 0.45):
            for i in range(6):
                m.beam(line(-2.7 + 0.9 * i, z), line(-1.8 + 0.9 * i, z), 0.016, 0.016, "paint", NONE)

    def hang(at, outline, h, tint, folds, seed, pegs=(0.0, 1.0), z=0.0):
        """Soft cloth: outline(v) gives its left and right side at v (0 at the line, 1 at its lower edge), in metres from `at`.
        It droops between its pegs, falls in folds that open downwards, and the wind has the lower edge a little."""
        cols, rows = (2, 1) if m.detail else (max(4, int(folds * 3)), 3)
        def P(u, v):
            l, r = outline(v); x = l + (r - l) * u
            gap = min(abs(u - p) for p in pegs) * (r - l)
            droop = 0.16 * min(gap, 0.35) * (1 - 0.6 * v)
            wave = math.sin(u * folds * 2 * math.pi + seed) + 0.4 * math.sin(u * folds * 3.7 * math.pi + seed * 2.3 + v * 1.4)
            deep = (0.010 + 0.045 * v ** 0.8) * wave + 0.10 * v * v * math.sin(seed * 1.7 + 0.8) + 0.03 * v
            low = 0.018 * v * math.sin(u * folds * 2 * math.pi + seed + 1.1) + 0.03 * v * (u - 0.5) * math.sin(seed)
            return line(at + x, z) + V(0, -h * v - droop + low, deep)
        def N(u, v):
            e = 0.02; a, b = P(min(1, u + e), v) - P(max(0, u - e), v), P(u, min(1, v + e)) - P(u, max(0, v - e))
            return unit(np.cross(b, a))
        for c in range(cols):
            for r in range(rows):
                q = [(c / cols, r / rows), (c / cols, (r + 1) / rows), ((c + 1) / cols, (r + 1) / rows), ((c + 1) / cols, r / rows)]
                p = [P(*k) for k in q]; n = [N(*k) for k in q]; flat = sum(n)
                uvs = [(0.30 + 0.12 * k[0], 0.30 + 0.12 * k[1]) for k in q]      # a calm spot of the plaster: cloth has no trowel marks
                for d in (1, -1):
                    # Both sides bend along the same diagonal, or they would cut through each other.
                    o = (0, 1, 2, 3) if np.dot(np.cross(p[1] - p[0], p[2] - p[0]), flat * d) > 0 else (0, 3, 2, 1)
                    m.poly([p[k] + n[k] * (0.0025 * d * (1 if np.dot(n[k], flat) > 0 else -1)) for k in o], flat * d, "plaster", tint, [uvs[k] for k in o], normals=[n[k] * d for k in o])

    sheet = lambda w: (lambda v: (-w / 2, w / 2))
    hang(-1.75, sheet(1.45), 1.38, NONE, 2.6, 0.4, (0, 0.33, 0.66, 1), -0.45)
    hang(-0.05, sheet(1.25), 1.12, ROOF, 2.2, 2.0, (0, 0.5, 1), -0.45)
    hang(1.45, sheet(0.62), 0.86, WALL, 1.3, 3.1, (0, 1), -0.45)
    # Shirts hang from their hem, sleeves down; trousers from the waist.
    for at, tint, k in ((-2.0, ACCENT, 0.9), (-1.05, NONE, 2.6), (0.85, ROOF, 4.0)):
        hang(at, lambda v: (-0.25 - 0.02 * v, 0.25 + 0.02 * v), 0.62, tint, 1.2, k, (0.06, 0.94), 0.45)
        for sd in (-1, 1):
            hang(at, lambda v, sd=sd: tuple(sorted((sd * (0.255 + 0.055 * max(0, v - 0.55)), sd * (0.268 + 0.17 * min(1, max(0, v - 0.40) * 2.6))))), 0.96, tint, 0.7, k + sd, (0, 1), 0.45) if not m.detail else None
    for sd in (-1, 1):
        hang(-0.1, lambda v, sd=sd: tuple(sorted((sd * 0.012 * (1 + 3 * v), sd * (0.20 + 0.01 * v)))), 1.0, ACCENT, 0.9, 1.5 + sd, (0, 1), 0.45)
    hang(1.85, sheet(0.66), 0.52, NONE, 1.4, 5.2, (0, 1), 0.45)
    return m


def bench():
    m = Model("bench")
    for i in range(1 if m.detail else 4):
        m.box(V(0, 0.45, -0.18 + i * 0.12) if not m.detail else V(0, 0.45, 0), (1.8, 0.04, 0.095 if not m.detail else 0.46), "planks", WALL)
    for i in range(1 if m.detail else 3):
        m.box(V(0, 0.62 + i * 0.13, 0.27 + i * 0.03) if not m.detail else V(0, 0.75, 0.3), (1.8, 0.1 if not m.detail else 0.36, 0.035), "planks", WALL)
    for x in (-0.75, 0.75):
        m.box(V(x, 0.22, 0), (0.06, 0.42, 0.44), "metal", ACCENT, skip="yY")
        m.beam(V(x, 0.42, 0.26), V(x, 0.95, 0.38), 0.05, 0.05, "metal", ACCENT)
    return m


def bin_():
    m = Model("bin")
    m.tube(V(0, 0, 0), V(0, 0.85, 0), 0.24, 0.27, 6 if m.detail else 10, "metal", ACCENT)
    m.lathe(V(0, 0.85, 0), [(0.3, 0), (0.3, 0.06), (0.1, 0.14), (0.0001, 0.15)], 6 if m.detail else 10, "metal", ACCENT)
    return m


def mailbox():
    m = Model("mailbox")
    m.box(V(0, 0.5, 0), (0.09, 1.0, 0.09), "planks", NONE, skip="yY")
    m.box(V(0, 1.12, 0), (0.2, 0.24, 0.46), "paint", ACCENT)
    if not m.detail:
        m.tube(V(0, 1.24, -0.23), V(0, 1.24, 0.23), 0.1, 0.1, 8, "paint", ACCENT, arc=(0, 180))
        m.box(V(0.12, 1.28, 0.08), (0.02, 0.18, 0.06), "paint", (0, 1, 0))
    return m


def pole_sign(name, sign, size, h, w=None):
    m = Model(name)
    m.tube(V(0, 0, 0.03), V(0, h + size / 2, 0.03), 0.035, 0.035, 6, "metal")
    m.box(V(0, h / 2, 0.03), (0.07, h, 0.07), "metal", NONE, skip="yY") if m.detail else None
    c = V(0, h, 0)
    col, row, cw, ch = SIGNS[sign]
    k = 8 if sign == "stop" else 14
    if sign in ("stop", "limit"):
        pts, uvs = [], []
        for i in range(k):
            a = 2 * math.pi * (i + 0.5) / k
            r = size / 2 / math.cos(math.pi / k)
            pts.append(c + V(math.cos(a) * r, math.sin(a) * r, 0))
            uvs.append(((col + cw * (0.5 + 0.49 * math.cos(a) / math.cos(math.pi / k))) / 8, 1 - (row + ch * (0.5 - 0.49 * math.sin(a) / math.cos(math.pi / k))) / 16))
        m.poly(pts, V(0, 0, -1), "signs", NONE, uvs)
        m.poly([p + V(0, 0, 0.012) for p in pts], V(0, 0, 1), "metal")
    else:
        board(m, sign, c, V(0, 0, -1), w or size, size, 0.02, frame=False)
        m.poly([c + V(x * (w or size) / 2, y * size / 2, 0.02) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], V(0, 0, 1), "metal")
    return m


def street_name(i):
    """A street name plate on a post, lettered on both sides."""
    m = Model("street%d" % i)
    m.tube(V(0, 0, 0), V(0, 2.7, 0), 0.04, 0.035, 6, "metal", ACCENT)
    if m.detail:
        m.box(V(0, 1.35, 0), (0.07, 2.7, 0.07), "metal", ACCENT, skip="yY")
    for n in (V(0, 0, -1), V(0, 0, 1)):
        board(m, "street%d" % i, V(0, 2.55, 0) + n * 0.035, n, 1.3, 0.34, 0.02, frame=False)
    return m


def welcome():
    m = Model("welcome")
    for x in (-2.3, 2.3):
        m.box(V(x, 0.95, 0.05), (0.5, 1.9, 0.5), "stone", NONE, skip="yY")
        m.box(V(x, 1.95, 0.05), (0.62, 0.12, 0.62), "paving")
    board(m, "welcome", V(0, 1.2, 0), V(0, 0, -1), 4.0, 1.0, 0.12)
    m.poly([V(-2.06, 0.6, 0.07), V(2.06, 0.6, 0.07), V(2.06, 1.8, 0.07), V(-2.06, 1.8, 0.07)], V(0, 0, 1), "planks")
    return m


def busstop():
    m = Model("busstop")
    m.box(V(0, 2.45, 0.1), (4.2, 0.12, 1.8), "paint", ACCENT)
    for x in (-1.95, 1.95):
        for z in (-0.55, 0.85):
            m.box(V(x, 1.2, z), (0.08, 2.4, 0.08), "metal", NONE, skip="yY")
    for x0, x1 in ((-1.9, -0.02), (0.02, 1.9)):
        for n, z in ((V(0, 0, -1), 0.84), (V(0, 0, 1), 0.86)):
            m.poly([V(x0, 0.35, z), V(x1, 0.35, z), V(x1, 2.2, z), V(x0, 2.2, z)], n, "paint", (0.35, 0.35, 0), spare=0.0)
    m.box(V(0, 0.48, 0.5), (3.2, 0.06, 0.42), "planks", WALL)
    for x in (-1.3, 1.3):
        m.box(V(x, 0.24, 0.5), (0.06, 0.45, 0.36), "metal", NONE, skip="yY")
    board(m, "bus", V(0, 2.45, -0.82), V(0, 0, -1), 1.3, 0.2, 0.03, frame=False)
    return m


def fountain():
    m = Model("fountain")
    k = 8 if m.detail else 20
    m.lathe(V(0, 0, 0), [(3.4, 0), (3.4, 0.5), (3.55, 0.55), (3.55, 0.68), (3.05, 0.68), (3.05, 0.3)], k, "stone")
    m.lathe(V(0, 0, 0), [(3.06, 0.5), (0.0001, 0.5)], k, "glass", NONE)
    m.lathe(V(0, 0, 0), [(0.6, 0.3), (0.5, 0.7), (0.3, 0.9), (0.24, 1.6), (0.45, 1.75), (1.35, 2.0), (1.4, 2.12), (1.2, 2.12), (0.3, 1.95), (0.16, 2.1), (0.14, 2.6), (0.5, 2.8), (0.52, 2.88), (0.1, 2.8), (0.05, 3.2), (0.0001, 3.25)], 6 if m.detail else 14, "paving")
    return m


def planter():
    m = Model("planter")
    m.box(V(0, 0.28, 0), (1.7, 0.56, 0.75), "stone", NONE, skip="y")
    m.box(V(0, 0.68, 0), (1.5, 0.34, 0.58), "hedge", NONE, skip="y")
    return m


def shed():
    m = Model("shed")
    b = block_walls(-1.5, 1.5, -1.2, 1.2)
    dress(m, b["front"], 2.1, "planks", WALL, [front_door(m, b["front"], 1.0, base=0.08, wd=0.95, hg=1.85, glass=False), win(m, b["front"], 2.3, wd=0.6, hg=0.6, y=1.1, sill=None, trim=0.07)], base=0.08)
    for k in ("left", "right", "back"):
        dress(m, b[k], 2.1, "planks", WALL, [], base=0.08)
    gable_roof(m, -1.5, 1.5, -1.2, 1.2, 2.1, 0.6, "shingle", eave=0.2, rake=0.18, gutter=False, wall_layer="planks")
    return m


def picnic():
    m = Model("picnic")
    m.box(V(0, 0.74, 0), (1.8, 0.05, 0.78), "planks")
    for z in (-0.72, 0.72):
        m.box(V(0, 0.44, z), (1.8, 0.05, 0.28), "planks")
    if not m.detail:
        for x in (-0.6, 0.6):
            m.beam(V(x, 0, -0.62), V(x, 0.72, -0.25), 0.08, 0.05, "planks")
            m.beam(V(x, 0, 0.62), V(x, 0.72, 0.25), 0.08, 0.05, "planks")
            m.beam(V(x, 0.4, -0.72), V(x, 0.4, 0.72), 0.08, 0.05, "planks")
    return m


def swings():
    m = Model("swings")
    for x in (-1.9, 1.9):
        for z in (-0.9, 0.9):
            m.beam(V(x, 0, z), V(x, 2.4, 0), 0.09, 0.09, "paint", ACCENT)
    m.beam(V(-2, 2.4, 0), V(2, 2.4, 0), 0.1, 0.1, "paint", ACCENT)
    for x in (-0.8, 0.8):
        for s in (-0.22, 0.22):
            if not m.detail:
                m.beam(V(x + s, 0.5, 0), V(x + s, 2.36, 0), 0.015, 0.015, "metal")
        m.box(V(x, 0.48, 0), (0.5, 0.04, 0.2), "planks", ROOF)
    return m


def slide():
    m = Model("slide")
    m.beam(V(0, 1.6, -0.3), V(0, 0.25, 2.3), 0.6, 0.05, "paint", ACCENT)
    for s in (-0.3, 0.3):
        m.beam(V(s, 1.72, -0.3), V(s, 0.37, 2.3), 0.05, 0.2, "paint", ROOF)
        for z in (-0.9, -0.3):
            m.beam(V(s, 0, z), V(s, 2.3 if z > -0.5 else 1.6, z), 0.06, 0.06, "paint", WALL)
        m.beam(V(s, 2.3, -0.3), V(s, 1.6, -1.6), 0.05, 0.05, "paint", WALL)
        m.beam(V(s, 1.6, -0.9), V(s, 0, -1.7), 0.05, 0.05, "paint", WALL)
    m.box(V(0, 1.6, -0.6), (0.6, 0.05, 0.6), "planks")
    for i in range(0 if m.detail else 4):
        m.box(V(0, 0.35 + i * 0.32, -1.55 + i * 0.16), (0.6, 0.04, 0.1), "planks")
    return m


def gazebo():
    m = Model("gazebo")
    k = 8
    m.lathe(V(0, 0, 0), [(3.1, 0), (3.1, 0.4), (0.0001, 0.4)], k, "stone")
    for i in range(k):
        a = 2 * math.pi * i / k
        x, z = math.cos(a) * 2.75, math.sin(a) * 2.75
        m.box(V(x, 1.65, z), (0.14, 2.5, 0.14), "paint", NONE, yaw=-math.degrees(a), skip="yY")
        b = 2 * math.pi * (i + 1) / k
        x2, z2 = math.cos(b) * 2.75, math.sin(b) * 2.75
        m.beam(V(x, 2.85, z), V(x2, 2.85, z2), 0.12, 0.2, "paint")
        if i != 5:
            rail(m, (x, z), (x2, z2), 0.4, 0.8, 0.16)
    m.lathe(V(0, 2.9, 0), [(3.4, 0), (1.2, 1.25), (0.5, 1.9), (0.0001, 2.3)], k, "shingle", ROOF)
    m.lathe(V(0, 2.88, 0), [(3.4, 0), (0.0001, 0.6)], k, "planks")
    return m


def bollard():
    m = Model("bollard")
    m.lathe(V(0, 0, 0), [(0.09, 0), (0.09, 0.75), (0.12, 0.8), (0.11, 0.9), (0.0001, 0.96)], 5 if m.detail else 8, "metal", ACCENT)
    return m


def cone():
    """A road worker's cone: a square foot, a slim body in the wall paint and two white bands."""
    m = Model("cone")
    k = 6 if m.detail else 12
    m.box(V(0, 0.02, 0), (0.38, 0.04, 0.38), "paint", (0.25, 0.25, 0.25), skip="y")
    r = lambda y: 0.135 - (y - 0.04) * 0.155
    for y0, y1, tint in ((0.04, 0.24, WALL), (0.24, 0.36, NONE), (0.36, 0.47, WALL), (0.47, 0.57, NONE), (0.57, 0.72, WALL)):
        m.lathe(V(0, 0, 0), [(r(y0), y0), (r(y1), y1)], k, "paint", tint)
    m.lathe(V(0, 0, 0), [(r(0.72), 0.72), (0.0001, 0.725)], k, "paint", WALL)
    return m


def ball():
    """A football standing on the ground: white, with twelve patches in the accent paint."""
    m = Model("ball")
    g, r = (1 + 5 ** 0.5) / 2, 0.11
    tops = [unit(V(*p)) for a in (-1, 1) for b in (-g, g) for p in ((0, a, b), (a, b, 0), (b, 0, a))]
    faces = [(i, j, k) for i in range(12) for j in range(i) for k in range(j)
             if all(np.linalg.norm(tops[a] - tops[b]) < 1.1 for a, b in ((i, j), (j, k), (i, k)))]
    up = V(0, r, 0)

    def patch(pts, tint):
        m.poly([up + p * r for p in pts], sum(pts), "paint", tint, uvs=[(p[0] * 0.05, p[1] * 0.05) for p in pts], normals=pts)
    if m.detail:
        for f in faces:
            patch([tops[i] for i in f], NONE)
        return m
    for i, j, k in faces:
        a, b, c = tops[i], tops[j], tops[k]
        cut = lambda p, q: unit(p * 2 + q)
        ab, ba, bc, cb, ca, ac = cut(a, b), cut(b, a), cut(b, c), cut(c, b), cut(c, a), cut(a, c)
        mid = unit(a + b + c)
        for t in ((a, ab, ac), (b, bc, ba), (c, ca, cb)):
            patch(t, ACCENT)
        for p, q in ((ab, ba), (ba, bc), (bc, cb), (cb, ca), (ca, ac), (ac, ab)):
            patch((mid, p, q), NONE)
    return m


# Fences: one 2 m panel each, running along x from 0 to 2, seen from both sides.

def fence_picket():
    m = Model("fence_picket")
    for y in (0.28, 0.72):
        m.beam(V(0, y, 0.02), V(2, y, 0.02), 0.04, 0.07, "paint")
    if m.detail:
        for d in (1, -1):
            m.poly([V(0, 0.1, 0), V(2, 0.1, 0), V(2, 0.85, 0), V(0, 0.85, 0)], V(0, 0, -d), "paint")
        return m
    for i in range(12):
        x = 0.083 + i * 0.1667
        m.box(V(x, 0.46, -0.012), (0.085, 0.8, 0.022), "paint", NONE, skip="yY")
        m.poly([V(x - 0.0425, 0.86, -0.023), V(x + 0.0425, 0.86, -0.023), V(x, 0.95, -0.023)], V(0, 0, -1), "paint")
        m.poly([V(x - 0.0425, 0.86, -0.001), V(x + 0.0425, 0.86, -0.001), V(x, 0.95, -0.001)], V(0, 0, 1), "paint")
    return m


def fence_board():
    m = Model("fence_board")
    for d, z in ((-1, -0.03), (1, 0.03)):
        m.poly([V(0, 0.05, z), V(2, 0.05, z), V(2, 1.6, z), V(0, 1.6, z)], V(0, 0, d), "planks", WALL)
    m.box(V(1, 1.63, 0), (2.0, 0.06, 0.12), "planks", WALL)
    m.box(V(0, 0.85, 0), (0.12, 1.7, 0.12), "planks", WALL, skip="y")
    return m


def broken(name, whole, missing, askew):
    """A run of fence that has seen better days: boards gone, one hanging by its last nail. missing, askew: which of the panel's boards."""
    m = Model(name)
    if m.detail:
        w = whole(); w.name = name; return w
    k = 12
    for i in range(k):
        x = (i + 0.5) * 2 / k; lean = 0.0; down = 0.0
        if i in missing: continue
        if i in askew: lean, down = 0.11, 0.07
        if whole is fence_board:
            a, b = V(x - lean * 0.2, 0.05 - down * 0.4, 0.0), V(x + lean, 1.6 - down, 0.03 if lean else 0.0)
            m.beam(a, b, 0.155, 0.05, "planks", WALL, up=V(0, 0, 1), skip="xX")
            m.poly([b + V(-0.08, 0, -0.025), b + V(0.08, 0, -0.025), b + V(0.08, 0, 0.025), b + V(-0.08, 0, 0.025)], UP, "planks", WALL)
        else:
            a, b = V(x - lean * 0.2, 0.06 - down * 0.4, -0.012), V(x + lean, 0.86 - down, -0.03 if lean else -0.012)
            m.beam(a, b, 0.085, 0.022, "paint", NONE, up=V(0, 0, 1), skip="xX")
            for d, z in ((-1, -0.011), (1, 0.011)):
                m.poly([b + V(-0.0425, 0, z), b + V(0.0425, 0, z), b + V(lean * 0.12, 0.09, z)], V(0, 0, d), "paint")
    if whole is fence_board:
        for y in (0.45, 1.25): m.beam(V(0, y, 0.05), V(2, y, 0.05), 0.05, 0.09, "planks", WALL)
        m.box(V(0, 0.85, 0), (0.12, 1.7, 0.12), "planks", WALL, skip="y")
    else:
        for y in (0.28, 0.72): m.beam(V(0, y, 0.02), V(2, y, 0.02), 0.04, 0.07, "paint")
    return m


def mailbox_old():
    """A letterbox a car once touched: it leans, and its lid stands open."""
    m = Model("mailbox_old"); up = unit(V(0.16, 1, 0.07)); ax = unit(np.cross(up, V(0, 0, 1))); az = np.cross(ax, up)
    m.obox(up * 0.48, ax, up, az, (0.09, 1.04, 0.09), "planks", NONE, skip="yY")
    m.obox(up * 1.12, ax, up, az, (0.2, 0.24, 0.46), "paint", ACCENT)
    if not m.detail:
        m.tube(up * 1.24 - az * 0.23, up * 1.24 + az * 0.23, 0.1, 0.1, 10, "paint", ACCENT)
        m.obox(up * 0.985 - az * 0.31 - up * 0.02, ax, unit(az * 0.3 + up), unit(az - up * 0.3), (0.2, 0.012, 0.17), "paint", ACCENT)
    return m


def crate(m, c, yaw, s=(0.52, 0.32, 0.36), tint=WALL):
    """An open crate of slats."""
    a = math.radians(yaw); ax, az = V(math.cos(a), 0, -math.sin(a)), V(math.sin(a), 0, math.cos(a)); c = np.asarray(c, float)
    if m.detail: m.obox(c + UP * s[1] / 2, ax, UP, az, s, "planks", tint, skip="y"); return
    t = 0.014; bh = s[1] / 3
    for i in range(3):
        y = UP * (bh * (i + 0.5))
        for d in (-1, 1):
            m.obox(c + y + az * d * (s[2] / 2 - t / 2), ax, UP, az, (s[0], bh * 0.80, t), "planks", tint, skip="xX")
            m.obox(c + y + ax * d * (s[0] / 2 - t / 2), ax, UP, az, (t, bh * 0.80, s[2] - 2 * t), "planks", tint, skip="zZ")
    m.obox(c + UP * 0.02, ax, UP, az, (s[0] - 2 * t, 0.012, s[2] - 2 * t), "planks", tint, skip="yxXzZ")


def crates():
    m = Model("crates")
    crate(m, V(0, 0, 0), 4); crate(m, V(0.60, 0, 0.06), -11); crate(m, V(0.17, 0.32, 0.02), 17)
    return m


def firewood():
    """Split logs stacked between two stakes against a wall."""
    m = Model("firewood"); rng = np.random.RandomState(5)
    if m.detail: m.box(V(0, 0.42, 0), (1.7, 0.84, 0.42), "planks", WALL, skip="y"); return m
    for x in (-0.88, 0.88): m.beam(V(x, 0, 0.0), V(x * 1.02, 1.05, 0.0), 0.06, 0.06, "planks", WALL)
    y = 0.0
    for r in range(7):
        n = 12 - (r == 6) * 5; x = -0.80 + 0.066 * (r % 2)
        for i in range(n):
            rad = 0.058 + 0.016 * rng.rand(); z = 0.05 * (rng.rand() - 0.5); q = V(x + 0.066, y + 0.062, 0); x += 0.133
            if x > 0.88: break
            m.tube(q + V(0, 0, z + 0.2), q + V(0, 0, z - 0.2), rad, rad, 5, "planks", WALL, cap=True, arc=(rng.rand() * 70, 360 + rng.rand() * 0))
        y += 0.112
    return m


def ladder():
    """A wooden ladder that leans against a wall behind it (the wall is at +z)."""
    m = Model("ladder")
    foot, top = V(0, 0, -0.75), V(0, 2.75, 0.0)
    for x in (-0.22, 0.22): m.beam(foot + V(x, 0, 0), top + V(x * 0.86, 0, 0), 0.045, 0.07, "planks", WALL, up=V(0, 0, 1))
    if not m.detail:
        for i in range(9):
            t = (i + 0.7) / 9.4; c = foot + (top - foot) * t; w = 0.22 * (1 - 0.14 * t)
            m.beam(c + V(-w, 0, 0), c + V(w, 0, 0), 0.035, 0.03, "planks", WALL)
    return m


def pots():
    """Clay pots by the back door, one tipped over, with a little earth."""
    m = Model("pots"); k = 7 if m.detail else 12
    def pot(c, r, h): m.lathe(c, [(r * 0.68, 0), (r * 0.94, h * 0.80), (r * 1.06, h * 0.80), (r * 1.06, h), (r * 0.90, h), (r * 0.84, h * 0.86), (0.0, h * 0.86)], k, "plaster", ROOF)
    pot(V(0, 0, 0), 0.17, 0.30); pot(V(0.38, 0, 0.09), 0.13, 0.23); pot(V(0.16, 0, -0.30), 0.10, 0.17)
    if not m.detail: m.tube(V(-0.42, 0.115, -0.05), V(-0.16, 0.10, -0.22), 0.085, 0.12, 10, "plaster", ROOF, cap=False); m.tube(V(-0.16, 0.10, -0.22), V(-0.42, 0.115, -0.05), 0.108, 0.075, 10, "soil", NONE, cap=True)
    return m


def timber():
    """Leftover boards on two bearers."""
    m = Model("timber"); rng = np.random.RandomState(3)
    if m.detail: m.box(V(0, 0.16, 0), (2.4, 0.2, 0.55), "planks", WALL, skip="y"); return m
    for x in (-0.8, 0.8): m.box(V(x, 0.04, 0), (0.09, 0.08, 0.7), "planks", WALL, skip="y")
    for r in range(4):
        for i in range(3 - (r == 3)):
            a = (rng.rand() - 0.5) * (0.05 + 0.10 * (r == 3)); L = 2.0 + 0.6 * rng.rand(); c = V((rng.rand() - 0.5) * 0.3, 0.10 + r * 0.042, -0.19 + 0.19 * i + 0.03 * (rng.rand() - 0.5))
            d = V(math.cos(a), 0, math.sin(a)); m.beam(c - d * L / 2, c + d * L / 2, 0.165, 0.036, "planks", WALL)
    return m


def fence_iron():
    m = Model("fence_iron")
    m.box(V(1, 0.15, 0), (2, 0.3, 0.24), "brick", NONE, skip="yxX")
    m.box(V(1, 0.32, 0), (2, 0.06, 0.3), "paving", NONE, skip="yxX")
    for y in (0.5, 1.12):
        m.beam(V(0, y, 0), V(2, y, 0), 0.03, 0.04, "metal", ACCENT)
    for i in range(0 if m.detail else 13):
        m.box(V(i * 0.1538 + 0.077, 0.8, 0), (0.022, 0.95, 0.022), "metal", ACCENT, skip="yY")
    m.box(V(0, 0.68, 0), (0.3, 1.36, 0.3), "brick", NONE, skip="y")
    m.box(V(0, 1.39, 0), (0.38, 0.08, 0.38), "paving")
    return m


def fence_wall():
    m = Model("fence_wall")
    m.box(V(1, 0.35, 0), (2, 0.7, 0.24), "stone", NONE, skip="yxX")
    m.box(V(1, 0.73, 0), (2, 0.08, 0.34), "paving", NONE, skip="yxX")
    return m


def hedge_low():
    m = Model("hedge_low")
    if m.detail:
        m.box(V(1, 0.45, 0), (2, 0.9, 0.6), "hedge", NONE, skip="y")
        return m
    # A clipped hedge: rounded shoulders, a wavy top and sides that bulge a little.
    n = 8
    prof = [(-0.27, 0.0), (-0.36, 0.3), (-0.35, 0.62), (-0.24, 0.84), (0.0, 0.92), (0.24, 0.84), (0.35, 0.62), (0.36, 0.3), (0.27, 0.0)]
    def wob(i, j):
        e = math.sin(math.pi * i / n)   # none at the ends, so panels meet
        return 1 + e * (0.07 * math.sin(i * 1.9 + j * 0.7) + 0.05 * math.sin(i * 3.3 + j * 1.9))
    pts = [[V(-0.06 + 2.12 * i / n, y * (wob(i, j) if y > 0.5 else 1), z * wob(i, j + 3)) for j, (z, y) in enumerate(prof)] for i in range(n + 1)]
    k = TILE["hedge"]
    run = [0]
    for a, b in zip(prof, prof[1:]):
        run.append(run[-1] + math.hypot(a[0] - b[0], a[1] - b[1]))
    def nrm(p):
        return unit(V(0.0, (p[1] - 0.45) * 0.9 + 0.22, p[2] * 1.6))
    for i in range(n):
        for j in range(len(prof) - 1):
            q = [pts[i][j], pts[i + 1][j], pts[i + 1][j + 1], pts[i][j + 1]]
            uv = [(2 * i / n / k, run[j] / k), (2 * (i + 1) / n / k, run[j] / k), (2 * (i + 1) / n / k, run[j + 1] / k), (2 * i / n / k, run[j + 1] / k)]
            m.poly(q, sum(nrm(p) for p in q), "hedge", NONE, uv, normals=[nrm(p) for p in q])
    for x, d in ((0, -1), (n, 1)):
        m.poly(pts[x], V(d, 0, 0), "hedge")   # shown only at a run's end
    return m


PROPS = [lamp, tall_lamp, power_pole, washing, bench, bin_, mailbox, welcome, busstop, fountain, planter, shed, picnic, swings, slide, gazebo, bollard, cone, ball,
         fence_picket, fence_board, lambda: broken("fence_board_old", fence_board, (4,), (8,)), lambda: broken("fence_picket_old", fence_picket, (3, 9), (6,)),
         mailbox_old, crates, firewood, ladder, pots, timber, fence_iron, fence_wall, hedge_low,
         lambda: pole_sign("sign_stop", "stop", 0.7, 2.2), lambda: pole_sign("sign_limit", "limit", 0.6, 2.2), lambda: pole_sign("sign_crossing", "crossing", 0.6, 2.2)] + \
        [(lambda i: lambda: street_name(i))(i) for i in range(1, 12)]
