"""The insides of the garage, the car wash and the station's shop, and the machines in them.

Colours are given straight (red, green, blue as seen) instead of the plots' paints. Lamps are worked out here once: every
corner keeps how much of the sky and how much of the lamps reaches it (`light`), so an inside costs the phone no light at all.
Saved by make_places.py into Art/Places/Resources/Places; loaded only when somebody comes near (Code/Runtime/Places)."""
from service import *
from civic import board
import machines as M
from machines import machine

WHITE = (1.0, 1.0, 1.0)
BLACK, STEEL, CHROME = (0.05, 0.05, 0.055), (0.62, 0.64, 0.66), (0.86, 0.88, 0.90)
RED, BLUE, YELLOW, GREEN, ORANGE = (0.72, 0.10, 0.08), (0.10, 0.27, 0.55), (0.93, 0.72, 0.14), (0.12, 0.42, 0.25), (0.88, 0.40, 0.10)
CREAM, SAGE, FLOOR, WOOD = (0.93, 0.90, 0.82), (0.42, 0.52, 0.47), (0.86, 0.86, 0.85), (0.80, 0.66, 0.48)
RAIL = 1.55          # where the wash bridge runs, from the middle
LIT = 5.0            # a lamp that is always on; between 4 and 5: a thing with light of its own (a cold cabinet)


def floor_grid(m, x0, x1, z0, z1, y, layer, tint, step=1.0, up=True, holes=()):
    us = np.linspace(0, x1 - x0, max(2, int(round((x1 - x0) / step)) + 1))
    vs = np.linspace(0, z1 - z0, max(2, int(round((z1 - z0) / step)) + 1))
    m.grid(V(x0, y, z0), V(1, 0, 0), V(0, 0, 1), us, vs, UP if up else -UP, layer, tint, holes)


def inner(m, a, b, h, layer, tint, holes=(), y=0.0, step=1.1, band=None, edge=None):
    """A wall seen from inside, from a to b (its face is to the left of the way), with openings (from, bottom, to, top), a painted band below."""
    a, b = V(a[0], y, a[1]), V(b[0], y, b[1])
    d = unit(b - a)
    n = np.cross(UP, d)
    L = np.linalg.norm(b - a)
    us = list(np.linspace(0, L, max(2, int(round(L / step)) + 1))) + [q for h_ in holes for q in (h_[0], h_[2])]
    vs = list(np.linspace(0, h, max(2, int(round(h / step)) + 1))) + [q for h_ in holes for q in (h_[1], h_[3]) if 0 <= q <= h]
    if band:
        top, lay2, t2 = band
        lo, hi = [v for v in vs if v < top] + [top], [top] + [v for v in vs if v > top]
        m.grid(a, d, UP, us, lo, n, lay2, t2, holes)
        m.grid(a, d, UP, us, hi, n, layer, tint, holes)
        m.grid(a + n * 0.004, d, UP, us, [top - 0.02, top + 0.02], n, "paint", BLACK, holes)
    else:
        m.grid(a, d, UP, us, vs, n, layer, tint, holes)
    if edge:
        for u0, v0, u1, v1 in holes:                       # the wall's thickness in the openings
            t = edge
            P = lambda u, v, k: a + d * u + UP * v - n * k
            for p, q, nn in (((u0, v0), (u0, v1), d), ((u1, v0), (u1, v1), -d), ((u0, v1), (u1, v1), -UP), ((u0, v0), (u1, v0), UP)):
                if nn is UP and v0 < 0.05:
                    continue
                m.poly([P(*p, 0), P(*q, 0), P(*q, t), P(*p, t)], nn, layer, tint)


def tube_light(m, c, L=1.5, along="x"):
    c = np.asarray(c, float)
    s = (L, 0.07, 0.16) if along == "x" else (0.16, 0.07, L)
    m.box(c, s, "paint", WHITE, skip="y")
    for k in (-0.04, 0.04):
        o = V(0, -0.05, k) if along == "x" else V(k, -0.05, 0)
        a = V(L * 0.48, 0, 0) if along == "x" else V(0, 0, L * 0.48)
        m.tube(c + o - a, c + o + a, 0.018, 0.018, 6, "paint", WHITE)
        for i in range(len(m.sp) - 24, len(m.sp)):
            m.sp[i] = LIT
    # A tube shines from its whole length: as one bright spot it threw the lift's hard shade on the wall, seen as pale and dark boards.
    for k in (-0.4, -0.2, 0.0, 0.2, 0.4):
        m.lamps.append((c - UP * 0.1 + (V(L * k, 0, 0) if along == "x" else V(0, 0, L * k)), 0.2))


def shine(m, start):
    for i in range(start, len(m.sp)):
        m.sp[i] = LIT


def picture(m, name, c, n, w, h=None, frame=BLACK, lit=False):
    s = len(m.sp)
    board(m, name, c, n, w, h, 0.03, frame=frame is not None, tint=frame or WHITE)
    for i in range(len(m.co) - 4, len(m.co)):
        m.co[i] = (1.0,) + WHITE
    if lit:
        shine(m, s)


# ---------------------------------------------------------------- the machines: ready-made ones, kept in their own shapes and colours

FLOOR_OF_THEIRS = ("Paver_A", "Paver_B", "Wall_Grey", "Conc", "Conc_Dark")        # each came standing on a small show floor
SHOP_RED = {"Paint_Orange": RED}


def lift_posts():
    return machine("two-post-car-lift", "Body", low=0.075, skip=FLOOR_OF_THEIRS, model="lift_posts")


def lift_arms():
    """What rises with the car; its zero is the floor, its pads are PAD high when it is down."""
    return machine("two-post-car-lift", "Carriage.*|Arm.*", model="lift_arms")


def wash_gantry():
    """The bridge that rolls over the car, along z like the car; zero on the floor under its middle."""
    return shifted(machine("automatic-car-wash", "Gantry|Rail_Wheel.*|.*Carriage", model="wash_gantry"), V(0, 0, 2.72))


def brush_side():
    return machine("automatic-car-wash", "Side_Brush_Left", about="Side_Brush_Left", lod=2, model="brush_side")


def brush_top():
    return machine("automatic-car-wash", "Top_Brush", about="Top_Brush", lod=2, model="brush_top")


def pump():
    """The pump on its own kerb. The hose in front is its own piece, so it can go to the car."""
    m = machine("fuel-pump", ".*", ".*Hose.*|Front_Nozzle", lod=2, colours=SHOP_RED, model="pump")
    hose(m, M.middles("fuel-pump", "Back_Hose")[::3], 0.017, steps=2, sides=6)
    return m


def pump_hose():
    m = machine("fuel-pump", "Front_Nozzle", lod=1, model="pump_hose")
    hose(m, M.middles("fuel-pump", "Front_Hose")[::3], 0.017, steps=2, sides=6)
    return m


def nozzle():
    """The nozzle by itself, zero at its grip."""
    return machine("fuel-pump", "Front_Nozzle", about="Front_Nozzle", lod=1, model="nozzle")


def charger():
    m = machine("electric-car-charger", ".*", "Cable.*", lod=2, model="charger")
    hose(m, M.middles("electric-car-charger", "Cable")[::3], 0.014, steps=2, sides=6)
    return m


def plug():
    return machine("electric-car-charger", "Plug", about="Plug", lod=1, model="plug")


def changer():
    return machine("tyre-changer", lod=2, low=0.075, skip=FLOOR_OF_THEIRS, model="changer")


def balancer():
    return machine("wheel-balancer", lod=2, low=0.075, skip=FLOOR_OF_THEIRS, model="balancer")


def compressor():
    return machine("air-compressor", drop="Hose.*|Blow.*|Puff.*|Air_Gun", lod=2, low=0.075, skip=FLOOR_OF_THEIRS, model="compressor")


def hoist():
    return machine("engine-hoist", lod=2, low=0.075, skip=FLOOR_OF_THEIRS, model="hoist")


def shifted(m, by):
    m.v = [p + by for p in m.v]
    return m


def hose(m, pts, r, colour=BLACK, steps=4, sides=7):
    """A soft line through points."""
    P = [np.asarray(p, float) for p in pts]
    out = []
    for i in range(len(P) - 1):
        a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(steps):
            t = k / steps
            out.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    out.append(P[-1])
    for a, b in zip(out, out[1:]):
        m.tube(a, b + unit(b - a) * r * 0.3, r, r, sides, "paint", colour)


# ---------------------------------------------------------------- pieces of our own, where none was at hand

def chest():
    m = Model("chest"); m.lamps = []
    m.box(V(0, 0.55, 0), (0.92, 0.86, 0.46), "paint", RED, skip="y")
    m.box(V(0, 0.995, 0), (0.94, 0.03, 0.48), "paint", BLACK)
    m.box(V(0, 1.21, 0.03), (0.88, 0.40, 0.38), "paint", RED, skip="y")
    m.box(V(0, 1.42, 0.03), (0.90, 0.03, 0.40), "paint", (0.55, 0.07, 0.06))
    for i, (y, h) in enumerate(((0.22, 0.20), (0.40, 0.15), (0.55, 0.13), (0.68, 0.11), (0.79, 0.10), (0.90, 0.10), (1.08, 0.11), (1.20, 0.10), (1.31, 0.09))):
        z = -0.232 if y < 1 else -0.162
        m.box(V(0, y, z - 0.008), (0.84, h * 0.88, 0.018), "paint", (0.78, 0.12, 0.09), skip="Z")
        m.box(V(0, y + h * 0.30, z - 0.028), (0.80, 0.016, 0.022), "metal", CHROME)
    for x in (-0.38, 0.38):
        for z in (-0.17, 0.17):
            m.tube(V(x - 0.02, 0.055, z), V(x + 0.02, 0.055, z), 0.055, 0.055, 10, "paint", BLACK, cap=True)
    m.beam(V(0.48, 0.75, -0.16), V(0.48, 0.75, 0.16), 0.025, 0.025, "metal", CHROME)
    return m


def bench_work():
    m = Model("workbench"); m.lamps = []
    m.box(V(0, 0.90, 0), (2.2, 0.06, 0.72), "wood", WOOD)
    for x in (-1.02, 1.02):
        for z in (-0.28, 0.28):
            m.box(V(x, 0.43, z), (0.06, 0.87, 0.06), "paint", (0.24, 0.30, 0.34), skip="yY")
    m.box(V(0, 0.24, 0.02), (2.05, 0.04, 0.60), "metal", STEEL)
    m.box(V(0.62, 0.68, -0.04), (0.60, 0.38, 0.58), "paint", (0.24, 0.30, 0.34))
    for i in range(3):
        m.box(V(0.62, 0.55 + i * 0.13, -0.34), (0.54, 0.11, 0.02), "paint", (0.30, 0.37, 0.42)); m.box(V(0.62, 0.57 + i * 0.13, -0.36), (0.2, 0.015, 0.02), "metal", CHROME)
    # a vise, cans, a rag, a box of parts
    m.box(V(-0.78, 1.00, -0.22), (0.16, 0.14, 0.18), "paint", (0.16, 0.30, 0.46)); m.box(V(-0.78, 1.06, -0.36), (0.18, 0.12, 0.05), "paint", (0.16, 0.30, 0.46))
    m.tube(V(-0.78, 1.0, -0.38), V(-0.78, 1.0, -0.50), 0.018, 0.018, 7, "metal", CHROME); m.tube(V(-0.88, 1.0, -0.49), V(-0.68, 1.0, -0.49), 0.01, 0.01, 6, "metal", CHROME)
    for i, c in enumerate((RED, (0.85, 0.85, 0.82), BLUE, YELLOW)):
        m.lathe(V(0.15 + i * 0.13, 0.93, 0.18), [(0.05, 0), (0.05, 0.15 + 0.03 * (i % 2)), (0.02, 0.18 + 0.03 * (i % 2)), (0.02, 0.21 + 0.03 * (i % 2)), (0.0001, 0.21 + 0.03 * (i % 2))], 9, "paint", c)
    m.box(V(-0.28, 0.98, 0.10), (0.40, 0.12, 0.26), "paint", BLUE, skip="Y"); m.box(V(-0.28, 0.99, 0.10), (0.36, 0.05, 0.22), "metal", STEEL)
    m.box(V(0.78, 0.945, -0.12), (0.30, 0.025, 0.22), "paint", ORANGE, yaw=18)
    picture(m, "tools_board", V(0, 1.72, 0.40), V(0, 0, -1), 2.0, 0.95, (0.30, 0.22, 0.14))
    return m


def tyre_rack():
    m = Model("tyre_rack"); m.lamps = []
    for x in (-1.0, 1.0):
        for z in (-0.24, 0.24):
            m.box(V(x, 0.98, z), (0.05, 1.96, 0.05), "paint", BLUE, skip="y")
    for y in (0.24, 1.02, 1.80):
        for z in (-0.22, 0.22):
            m.beam(V(-1, y, z), V(1, y, z), 0.04, 0.06, "paint", ORANGE)
    for j, y in enumerate((0.24, 1.02)):
        for i in range(7):
            tyre2(m, V(-0.84 + i * 0.28, y + 0.36, 0), V(1, 0, 0), 0.325, 0.22)
    return m


def tyre2(m, c, axis, r=0.32, w=0.21, sides=16, rim=None):
    s = len(m.co)
    tyre(m, c, axis, r, w, sides)
    for i in range(s, len(m.co)):
        m.co[i] = (1.0,) + (0.075, 0.075, 0.08)
    if rim:
        d = unit(np.asarray(axis, float))
        for k in (-1, 1):
            m.tube(np.asarray(c) + d * k * w * 0.2, np.asarray(c) + d * k * w * 0.28, r * 0.60, r * 0.58, sides, "metal", rim, cap=True) if k > 0 else m.tube(np.asarray(c) + d * k * w * 0.2, np.asarray(c) + d * k * w * 0.28, r * 0.60, r * 0.58, sides, "metal", rim, cap=True)


def shelf(name="shelf", seed=0, rows=4, back=(0.78, 0.76, 0.70)):
    """A shop shelf of 2 m with rows of goods; the goods are pictures standing a little behind the edge, with boxes in front."""
    m = Model(name); m.lamps = []
    w, d, h = 2.0, 0.42, 0.40 * rows + 0.18
    m.box(V(0, h / 2, d / 2 - 0.015), (w, h, 0.03), "paint", back)
    for x in (-1, 1):
        m.box(V(x * (w / 2 - 0.015), h / 2, 0), (0.03, h, d), "paint", back)
    for i in range(rows + 1):
        y = 0.12 + i * 0.40 if i < rows else h
        m.box(V(0, y, 0), (w, 0.03, d), "paint", back)
        if i == rows:
            continue
        m.box(V(0, y - 0.005, -d / 2 - 0.006), (w, 0.045, 0.012), "paint", (0.92, 0.90, 0.84))
        r = (i * 2 + seed) % 7
        col, row, cw, ch = SIGNS2["shelf%d" % r]
        a = (0.0, 0.5)[(i + seed) % 2]
        for z, sh in ((-d / 2 + 0.05, 0.0), (0.02, 0.17)):
            f = V(0, y + 0.015, z)
            u0, u1 = (a + sh) % 0.5 + 0.004, (a + sh) % 0.5 + 0.49
            v0, v1 = 1 - (row + ch) / 16 + 0.002, 1 - row / 16 - 0.002
            q = np.linspace(-w / 2 + 0.03, w / 2 - 0.03, 6); U = np.linspace(u0, u1, 6)          # in pieces, so that the light on them is known at more places
            for j in range(5):
                m.poly([f + V(q[j], 0, 0), f + V(q[j + 1], 0, 0), f + V(q[j + 1], 0.31, 0), f + V(q[j], 0.31, 0)], V(0, 0, -1), "signs2", WHITE, [(U[j], v0), (U[j + 1], v0), (U[j + 1], v1), (U[j], v1)])
    return m


def fridge():
    """A cold cabinet with drinks behind a glass door and its own light."""
    m = Model("fridge"); m.lamps = []
    m.box(V(0, 1.0, 0.02), (1.3, 2.0, 0.66), "paint", (0.13, 0.14, 0.15), skip="y")
    s = len(m.sp)
    m.poly([V(-0.58, 0.18, -0.315), V(0.58, 0.18, -0.315), V(0.58, 1.72, -0.315), V(-0.58, 1.72, -0.315)], V(0, 0, -1), "paint", (0.78, 0.86, 0.90))
    for i in range(4):
        y = 0.20 + i * 0.38
        col, row, cw, ch = SIGNS2["shelf%d" % (1 if i % 2 else 4)]
        v0, v1 = 1 - (row + ch) / 16 + 0.002, 1 - row / 16 - 0.002
        u = 0.02 + i * 0.17
        m.poly([V(-0.57, y, -0.322), V(0.57, y, -0.322), V(0.57, y + 0.30, -0.322), V(-0.57, y + 0.30, -0.322)], V(0, 0, -1), "signs2", WHITE, [(u, v0), (u + 0.3, v0), (u + 0.3, v1), (u, v1)])
        m.box(V(0, y - 0.01, -0.33), (1.16, 0.015, 0.03), "metal", CHROME)
    for i in range(s, len(m.sp)):
        m.sp[i] = 4.75
    for x in (-0.61, 0.0, 0.61):
        m.box(V(x, 0.95, -0.345), (0.05, 1.62, 0.04), "metal", (0.2, 0.2, 0.22))
    for y in (0.15, 1.75):
        m.box(V(0, y, -0.345), (1.27, 0.06, 0.04), "metal", (0.2, 0.2, 0.22))
    m.box(V(0, 1.88, -0.335), (1.24, 0.18, 0.02), "paint", (0.14, 0.36, 0.60))
    for x in (-0.08, 0.08):
        m.box(V(x, 1.0, -0.385), (0.02, 0.42, 0.03), "metal", CHROME)
    return m


def counter():
    m = Model("counter"); m.lamps = []
    m.box(V(0, 0.48, 0), (2.3, 0.94, 0.62), "wood", (0.86, 0.74, 0.58), skip="y")
    m.box(V(0, 0.97, 0), (2.42, 0.05, 0.74), "paint", (0.22, 0.23, 0.25))
    m.box(V(0.45, 1.06, 0.05), (0.42, 0.13, 0.42), "paint", BLACK)
    m.box(V(0.45, 1.27, 0.14), (0.40, 0.28, 0.04), "paint", BLACK)
    picture(m, "screen", V(0.45, 1.27, 0.17), V(0, 0, 1), 0.36, 0.24, None, True)
    m.box(V(0.05, 1.03, -0.12), (0.10, 0.07, 0.18), "paint", BLACK)
    for i in range(3):
        m.box(V(-0.85 + i * 0.26, 1.06, -0.14), (0.22, 0.14, 0.20), "paint", ((0.74, 0.52, 0.18), (0.52, 0.18, 0.16), (0.20, 0.42, 0.30))[i], skip="yY")
        m.box(V(-0.85 + i * 0.26, 1.10, -0.14), (0.19, 0.05, 0.17), "paint", ((0.92, 0.72, 0.34), (0.86, 0.34, 0.28), (0.52, 0.70, 0.36))[i])
    return m


# These move or stand outside, so each is a piece of its own; the others are part of their room.
MACHINES = [lift_arms, wash_gantry, brush_side, brush_top, pump, pump_hose, nozzle, charger, plug]


# ---------------------------------------------------------------- the three insides

def with_(m, other, at, yaw=0.0):
    o = other() if callable(other) else other
    m.add(o, at, yaw)
    p = np.array(o.v)
    # what one bumps into: a box round the whole piece; the lift's two posts have one each
    for q in ([p[p[:, 0] < 0], p[p[:, 0] > 0]] if o.name == "lift_posts" else [p]):
        lo, hi = q[q[:, 1] < 1.9].min(0), q.max(0)
        hi[[0, 2]] = q[q[:, 1] < 1.9].max(0)[[0, 2]]
        solid(m, (lo + hi) / 2, hi - lo, at, yaw)
    return m


def solid(m, c, size, at=(0, 0, 0), yaw=0.0):
    """Something one can't walk through."""
    a = math.radians(yaw)
    c = np.asarray(c, float)
    c = V(c[0] * math.cos(a) + c[2] * math.sin(a), c[1], -c[0] * math.sin(a) + c[2] * math.cos(a)) + np.asarray(at, float)
    if not hasattr(m, "solids"):
        m.solids = []
    m.solids.append((*c, *np.maximum(size, 0.03), yaw))


def sill(m, xa, xb, za, zb, y, down, way):
    """The floor inside a doorway, and the step down on its lower side (+x, or -z for a way out to the front)."""
    xs, zs = [xa] + [xa + (xb - xa) * k for k in (0.12, 0.5, 0.88)] + [xb], [za] + [za + (zb - za) * k for k in (0.12, 0.5, 0.88)] + [zb]      # corners away from the walls, where light comes
    m.grid(V(0, y, 0), V(1, 0, 0), V(0, 0, 1), xs, zs, UP, "concrete", (0.62, 0.60, 0.57))
    if way == "x":
        m.poly([V(xb, down, za), V(xb, down, zb), V(xb, y, zb), V(xb, y, za)], V(1, 0, 0), "concrete", (0.5, 0.48, 0.46))
    else:
        m.poly([V(xa, down, za), V(xb, down, za), V(xb, y, za), V(xa, y, za)], V(0, 0, -1), "concrete", (0.5, 0.48, 0.46))


def garage_in():
    m = Model("garage_in"); m.lamps = []
    t = 0.25
    x0, x1, z0, z1, h = GO + t, GX1 - t, GZ0 + t, GZ1 - t, 4.45
    floor_grid(m, x0, x1, z0, z1, 0.02, "concrete", FLOOR, 0.42)
    for b in BAYS:                                         # thresholds
        m.poly([V(b - DOOR_W / 2, 0.02, GZ0 - 0.02), V(b + DOOR_W / 2, 0.02, GZ0 - 0.02), V(b + DOOR_W / 2, 0.02, z0), V(b - DOOR_W / 2, 0.02, z0)], UP, "concrete", FLOOR)
    W, S = CREAM, (1.4, "wornbrick", SAGE)
    H = lambda bx: (bx - DOOR_W / 2 - x0, 0.0, bx + DOOR_W / 2 - x0, DOOR_H)
    inner(m, (x1, z0), (x0, z0), h, "wornbrick", W, [(x1 - b - DOOR_W / 2, 0.0, x1 - b + DOOR_W / 2, DOOR_H) for b in BAYS], band=S, edge=0.11)
    inner(m, (x1, z1), (x1, z0), h, "wornbrick", W, band=S)
    inner(m, (x0, z1), (x1, z1), h, "wornbrick", W, band=S)
    inner(m, (x0, z0), (x0, z1), h, "wornbrick", W, [(3.2, 0.0, 4.2, 2.1)], band=S, edge=0.16)
    floor_grid(m, x0, x1, z0, z1, h, "metal", (0.90, 0.91, 0.90), 1.4, up=False)
    for z in (-3.4, -0.2, 3.0):                            # steel beams under the roof
        m.box(V((x0 + x1) / 2, h - 0.16, z), (x1 - x0, 0.26, 0.12), "paint", (0.30, 0.33, 0.36), skip="xXY")
        m.box(V((x0 + x1) / 2, h - 0.30, z), (x1 - x0, 0.03, 0.22), "paint", (0.30, 0.33, 0.36), skip="xX")
    for x in (-2.9, 0.25, 3.3, 6.5):
        for z in (-1.9, 1.5):
            tube_light(m, V(x, h - 0.45, z), 1.7, "z")
    # yellow lines round the bays
    for b in BAYS:
        for s in (-1, 1):
            m.poly([V(b + s * 2.05 - 0.05, 0.024, z0 + 0.4), V(b + s * 2.05 + 0.05, 0.024, z0 + 0.4), V(b + s * 2.05 + 0.05, 0.024, 3.1), V(b + s * 2.05 - 0.05, 0.024, 3.1)], UP, "paint", (0.80, 0.62, 0.16))
    with_(m, lift_posts, (BAYS[0], 0.02, -0.6))
    with_(m, bench_work, (-2.55, 0.02, z1 - 0.45))
    with_(m, chest, (-0.75, 0.02, z1 - 0.32))
    with_(m, tyre_rack, (1.35, 0.02, z1 - 0.32))
    with_(m, changer, (3.75, 0.02, z1 - 1.0), 6)
    with_(m, balancer, (7.6, 0.02, 1.3), 90)
    with_(m, chest, (8.0, 0.02, -0.2), 90)
    with_(m, compressor, (-3.35, 0.02, -3.4), 90)
    with_(m, hoist, (6.0, 0.02, 3.0), -35)
    for i, (x, z, c) in enumerate(((7.85, 4.75, BLUE), (7.2, 4.9, (0.24, 0.25, 0.27)), (7.95, 4.1, RED))):
        drum(m, x, z, c)
        solid(m, (x, 0.45, z), (0.5, 0.9, 0.5))
    for j, (x, z, n) in enumerate(((5.6, 4.75, 4), (6.35, 4.85, 3))):
        for i in range(n):
            tyre2(m, V(x + 0.02 * (i % 2), 0.13 + i * 0.215, z), UP, 0.33, 0.21, 16)
        solid(m, (x, 0.11 * n, z), (0.6, 0.22 * n, 0.6))
    # on the walls: posters, a clock's worth of notes, an extinguisher, hoses on a reel, oil on a shelf
    picture(m, "map", V(x1 - 0.03, 2.3, 3.2), V(-1, 0, 0), 0.9, None, (0.24, 0.16, 0.10))
    picture(m, "no_smoking", V(x1 - 0.03, 2.2, 0.2), V(-1, 0, 0), 0.5, None, None)
    m.box(V(4.9, 1.75, z1 - 0.15), (1.7, 0.04, 0.28), "wood", WOOD)
    picture(m, "oilcans", V(4.9, 1.93, z1 - 0.22), V(0, 0, -1), 1.6, 0.32, None)
    m.tube(V(x1 - 0.13, 0.62, -0.9), V(x1 - 0.13, 1.08, -0.9), 0.075, 0.075, 12, "paint", RED); m.lathe(V(x1 - 0.13, 1.08, -0.9), [(0.075, 0), (0.03, 0.06), (0.03, 0.12), (0.0001, 0.12)], 10, "paint", BLACK)
    m.tube(V(x1 - 0.22, 2.25, -2.4), V(x1 - 0.02, 2.25, -2.4), 0.26, 0.26, 18, "paint", (0.16, 0.30, 0.46), cap=False)
    for r in (0.20, 0.23):
        pts = [V(x1 - 0.12, 2.25 + math.cos(a) * r, -2.4 + math.sin(a) * r) for a in np.linspace(0, 2 * math.pi, 14)]
        for a, b in zip(pts, pts[1:]):
            m.tube(a, b, 0.02, 0.02, 6, "paint", YELLOW)
    hose(m, [V(x1 - 0.12, 2.0, -2.4), V(x1 - 0.12, 1.4, -2.42), V(x1 - 0.16, 1.0, -2.36)], 0.014, YELLOW)

    # the office
    a0, a1, b0, b1, k = GX0 + 0.2, GO - 0.06, GZ0 + 1.2, GZ1 - 1.8, 2.85
    floor_grid(m, a0, a1, b0, b1, 0.12, "planks", (0.94, 0.80, 0.64), 0.42)
    inner(m, (a1, b0), (a0, b0), k, "plaster", CREAM, [(a1 - (GX0 + 3.95), 0.0, a1 - (GX0 + 2.95), 2.35), (a1 - (GX0 + 2.35), 0.63, a1 - (GX0 + 0.35), 2.38)], y=0.12, edge=0.06)
    inner(m, (a0, b0), (a0, b1), k, "plaster", CREAM, y=0.12)
    inner(m, (a0, b1), (a1, b1), k, "plaster", CREAM, y=0.12)
    inner(m, (a1, b1), (a1, b0), k, "plaster", CREAM, [(b1 - (z0 + 4.2), 0.0, b1 - (z0 + 3.2), 1.98)], y=0.12, edge=0.15)
    sill(m, a1, x0, z0 + 3.2, z0 + 4.2, 0.12, 0.02, "x")
    sill(m, GX0 + 2.95, GX0 + 3.95, GZ0 + 0.98, b0, 0.12, 0.0, "z")
    floor_grid(m, a0, a1, b0, b1, k + 0.12, "plaster", (0.96, 0.95, 0.92), 1.3, up=False)
    tube_light(m, V((a0 + a1) / 2, k + 0.05, (b0 + b1) / 2 - 1.2), 1.5); tube_light(m, V((a0 + a1) / 2, k + 0.05, (b0 + b1) / 2 + 1.4), 1.5)
    with_(m, counter, ((a0 + a1) / 2 - 0.35, 0.12, 0.4), 180)
    picture(m, "map", V(a0 + 0.02, 1.75, -1.6), V(1, 0, 0), 0.8, None, (0.24, 0.16, 0.10))
    picture(m, "notice", V(a0 + 0.02, 1.7, -0.4), V(1, 0, 0), 0.5, None, (0.3, 0.3, 0.32))
    with_(m, shelf("s1", 2, 4), ((a0 + a1) / 2, 0.12, b1 - 0.22))
    for z in (-3.4, -2.65):                                # two chairs for those who wait
        chair(m, V(a0 + 0.42, 0.12, z), 90)
        solid(m, (a0 + 0.42, 0.4, z), (0.45, 0.6, 0.45))
    solid(m, ((x0 + x1) / 2, -0.03, 0), (x1 - x0 + 0.1, 0.1, 2 * GZ1))
    solid(m, ((a0 + x0) / 2 + 0.02, 0.02, (b0 + b1) / 2), (x0 - a0, 0.2, b1 - b0 + 0.4))
    solid(m, ((x0 + x1) / 2, h + 0.2, 0), (x1 - x0, 0.3, z1 - z0))
    return m


def chair(m, c, yaw, colour=(0.20, 0.36, 0.44)):
    o = Model("chair")
    o.box(V(0, 0.45, 0), (0.46, 0.05, 0.44), "paint", colour)
    o.box(V(0, 0.76, 0.21), (0.44, 0.34, 0.04), "paint", colour)
    for x in (-0.2, 0.2):
        for z in (-0.19, 0.2):
            o.box(V(x, 0.22, z), (0.025, 0.44, 0.025), "metal", STEEL, skip="yY")
        o.box(V(x, 0.62, 0.22), (0.025, 0.36, 0.025), "metal", STEEL)
    m.add(o, c, yaw)


def carwash_in():
    m = Model("carwash_in"); m.lamps = []
    t = 0.22
    x0, x1, z0, z1, h = -WX + t, WX - t, -WZ + t, WZ - t, WH - 0.12
    floor_grid(m, -WX - 0.02, WX + 0.02, z0, z1, 0.02, "concrete", (0.72, 0.75, 0.76), 0.9)
    T = (0.90, 0.95, 0.97)
    band = (1.05, "tiles", (0.22, 0.52, 0.62))
    d = WDOOR[0] / 2
    big = [(u - t - 1.15, 0.95, u - t + 1.15, 3.1) for u in (1.75, 4.85, 8.35, 11.45)]
    inner(m, (x1, z0), (x0, z0), h, "tiles", T, [(x1 - x0 - b, y0, x1 - x0 - a, y1) for a, y0, b, y1 in big], band=(0.90, "tiles", (0.22, 0.52, 0.62)), edge=0.08)
    inner(m, (x0, z1), (x1, z1), h, "tiles", T, band=band)
    inner(m, (x0, z0), (x0, z1), h, "tiles", T, [(-z0 - d, 0.0, -z0 + d, WDOOR[1])], band=band, edge=0.08)
    inner(m, (x1, z1), (x1, z0), h, "tiles", T, [(z1 - d, 0.0, z1 + d, WDOOR[1])], band=band, edge=0.08)
    floor_grid(m, x0, x1, z0, z1, h, "paint", (0.90, 0.92, 0.92), 1.3, up=False)
    for x in (-4.6, -1.5, 1.6, 4.7):
        for z in (-1.7, 1.7):
            tube_light(m, V(x, h - 0.1, z), 1.6)
    # rails, a drain down the middle, wheel guides, a lamp that says stop and go
    for z in (-RAIL, RAIL):
        m.box(V(0, 0.05, z), (2 * WX - 0.6, 0.06, 0.07), "metal", STEEL, skip="y")
    m.box(V(0, 0.03, 0), (2 * WX - 1.2, 0.03, 0.26), "metal", (0.36, 0.37, 0.38), skip="y")
    for z in (-1.12, 1.12):
        m.tube(V(-WX + 0.5, 0.10, z), V(-1.0, 0.10, z), 0.05, 0.05, 8, "paint", YELLOW, cap=True)
        m.tube(V(-WX + 0.5, 0.10, z), V(-WX + 0.1, 0.10, z * 1.18), 0.05, 0.05, 8, "paint", YELLOW, cap=True)
    m.box(V(x1 - 0.14, 2.55, 2.45), (0.14, 0.62, 0.3), "paint", BLACK)
    for i, c in enumerate(((0.95, 0.20, 0.12), (0.20, 0.90, 0.35))):
        s = len(m.sp)
        m.tube(V(x1 - 0.21, 2.70 - i * 0.28, 2.45), V(x1 - 0.225, 2.70 - i * 0.28, 2.45), 0.1, 0.1, 14, "paint", c, cap=True)
        if i:
            shine(m, s)
    for x in (-3, 0, 3):                                    # water pipes along the back wall
        m.box(V(x, 2.95, z1 - 0.05), (0.06, 0.10, 0.1), "metal", STEEL)
    m.tube(V(x0 + 0.1, 2.95, z1 - 0.12), V(x1 - 0.1, 2.95, z1 - 0.12), 0.04, 0.04, 9, "metal", CHROME)
    m.tube(V(x0 + 0.1, 2.80, z1 - 0.12), V(x1 - 0.1, 2.80, z1 - 0.12), 0.03, 0.03, 9, "paint", BLUE)
    solid(m, (0, -0.03, 0), (2 * WX + 0.04, 0.1, 2 * WZ - 0.4))
    for z in (-1.42, 1.42):
        solid(m, (-WX / 2, 0.08, z), (WX, 0.14, 0.1))
    return m


def washer():
    """The place to wash a car by hand: a post with a hose on a swinging arm, its lance in a holder."""
    m = Model("washer"); m.lamps = []
    m.box(V(0, 0.06, 0), (0.7, 0.12, 0.6), "concrete", (0.8, 0.8, 0.8), skip="y")
    m.box(V(0, 0.95, 0), (0.46, 1.66, 0.34), "paint", (0.12, 0.42, 0.50), skip="y")
    m.box(V(0, 1.83, 0), (0.52, 0.10, 0.40), "paint", (0.90, 0.92, 0.92))
    picture(m, "screen", V(0, 1.50, -0.175), V(0, 0, -1), 0.26, 0.17, None, True)
    for i, c in enumerate((GREEN, YELLOW, RED)):
        m.tube(V(-0.10 + i * 0.10, 1.28, -0.165), V(-0.10 + i * 0.10, 1.28, -0.19), 0.028, 0.024, 10, "paint", c, cap=True)
    m.tube(V(0.0, 1.8, 0.05), V(0.0, 2.95, 0.05), 0.03, 0.03, 9, "metal", CHROME)
    m.tube(V(0.0, 2.95, 0.05), V(0.0, 3.0, -1.1), 0.024, 0.024, 9, "metal", CHROME)
    hose(m, [V(0, 3.0, -1.1), V(0.02, 2.5, -1.12), V(0.16, 1.6, -0.75), V(0.30, 0.9, -0.42), V(0.33, 0.55, -0.24), V(0.30, 0.75, -0.12)], 0.013, BLACK, 5, 7)
    m.box(V(0.29, 0.75, -0.06), (0.10, 0.14, 0.14), "paint", BLACK)
    m.tube(V(0.30, 0.72, -0.12), V(0.27, 1.45, -0.10), 0.014, 0.012, 8, "metal", STEEL)
    m.box(V(0.30, 0.86, -0.12), (0.05, 0.17, 0.05), "paint", (0.10, 0.10, 0.11))
    return m


def lance():
    """The washer's lance in a hand; zero at the grip, water leaves at the far end of +z."""
    m = Model("lance"); m.lamps = []
    m.box(V(0, 0.0, 0.0), (0.045, 0.14, 0.05), "paint", (0.10, 0.10, 0.11)); m.box(V(0, 0.07, 0.08), (0.05, 0.055, 0.22), "paint", (0.12, 0.42, 0.50))
    m.tube(V(0, 0.07, 0.18), V(0, 0.07, 0.78), 0.012, 0.010, 8, "metal", STEEL); m.tube(V(0, 0.07, 0.76), V(0, 0.07, 0.82), 0.018, 0.014, 8, "paint", BLACK, cap=True)
    return m


def can():
    """A petrol can; zero under its grip."""
    m = Model("can"); m.lamps = []
    m.box(V(0, -0.24, 0), (0.17, 0.30, 0.32), "paint", RED); m.box(V(0, -0.075, 0.02), (0.13, 0.035, 0.24), "paint", RED)
    for z in (-0.09, 0.10):
        m.box(V(0, -0.045, z), (0.035, 0.06, 0.03), "paint", RED)
    m.box(V(0, -0.005, 0.005), (0.036, 0.032, 0.22), "paint", RED)
    m.tube(V(0, -0.09, -0.13), V(0, 0.05, -0.21), 0.022, 0.014, 8, "paint", BLACK, cap=True)
    m.box(V(0.087, -0.24, 0), (0.006, 0.12, 0.18), "paint", (0.86, 0.84, 0.76)); m.box(V(-0.087, -0.24, 0), (0.006, 0.12, 0.18), "paint", (0.86, 0.84, 0.76))
    return m


def petrol_in():
    m = Model("petrol_in"); m.lamps = []
    t = 0.2
    x0, x1, z0, z1, h = -PX + t, PX - t, -PZ + t, PZ - 1.9, 2.95
    y = 0.10
    floor_grid(m, x0, x1, z0, z1, y, "tiles", (0.80, 0.78, 0.74), 0.36)
    front = [(2.35, 0.45, 3.7, 2.15), (5.6, 0.0, 1.7, 2.6), (8.85, 0.45, 3.7, 2.15)]
    inner(m, (x1, z0), (x0, z0), h, "plaster", CREAM, [(2 * PX - u - w / 2 - t, b, 2 * PX - u + w / 2 - t, b + g) for u, b, w, g in front], y=y, edge=0.06)
    inner(m, (x0, z0), (x0, z1), h, "plaster", CREAM, y=y)
    inner(m, (x0, z1), (x1, z1), h, "plaster", CREAM, y=y)
    m.box(V(0, y + 2.55, z1 - 0.02), (x1 - x0, 0.42, 0.04), "paint", RED, skip="xXZ")
    inner(m, (x1, z1), (x1, z0), h, "plaster", CREAM, y=y)
    floor_grid(m, x0, x1, z0, z1, y + h, "plaster", (0.97, 0.96, 0.93), 1.3, up=False)
    for x in (-3.6, 0, 3.6):
        for z in (-2.0, 0.3):
            tube_light(m, V(x, y + h - 0.08, z), 1.4)
    with_(m, counter, (3.5, y, -0.55), 90)
    with_(m, shelf("s2", 4, 4), (4.55, y, z1 - 0.22))
    for i, x in enumerate((-4.6, -3.2, -1.8, -0.4)):
        with_(m, fridge, (x, y, z1 - 0.36))
    with_(m, shelf("s3", 1, 3), (-2.4, y, -0.95)); with_(m, shelf("s4", 5, 3), (-2.4, y, -0.53), 180)
    with_(m, shelf("s5", 3, 4), (x0 + 0.22, y, -1.6), -90)
    # a newspaper stand, a coffee machine, a bin
    m.box(V(1.35, y + 0.55, z1 - 0.32), (0.9, 0.9, 0.55), "wood", (0.86, 0.74, 0.58), skip="y"); m.box(V(1.35, y + 1.02, z1 - 0.32), (0.96, 0.04, 0.60), "paint", (0.22, 0.23, 0.25))
    m.box(V(1.20, y + 1.30, z1 - 0.28), (0.44, 0.52, 0.42), "paint", BLACK); picture(m, "screen", V(1.20, y + 1.42, z1 - 0.50), V(0, 0, -1), 0.24, 0.16, None, True)
    m.box(V(1.20, y + 1.12, z1 - 0.50), (0.26, 0.04, 0.10), "metal", CHROME)
    for i in range(3):
        m.lathe(V(1.55 + (i % 2) * 0.1, y + 1.04, z1 - 0.40 + i * 0.07), [(0.03, 0), (0.042, 0.11), (0.0001, 0.11)], 9, "paint", WHITE)
    picture(m, "map", V(x1 - 0.02, y + 1.7, -2.3), V(-1, 0, 0), 0.8, None, (0.24, 0.16, 0.10))
    picture(m, "oilcans", V(x1 - 0.12, y + 1.25, 0.55), V(-1, 0, 0), 1.2, 0.26, None)
    m.box(V(x1 - 0.14, y + 1.10, 0.55), (0.24, 0.03, 1.25), "wood", WOOD)
    sill(m, -0.85, 0.85, -PZ - 0.02, z0, y, 0.0, "z")
    solid(m, (1.35, y + 0.6, z1 - 0.32), (0.96, 1.2, 0.6))
    solid(m, (0, 0.0, (z0 + z1) / 2), (x1 - x0 + 0.3, 0.2, z1 - z0 + 0.3))
    solid(m, (0, 1.6, z1 + 0.1), (x1 - x0, 3.2, 0.2))
    return m


INSIDES = [garage_in, carwash_in, petrol_in]


# ---------------------------------------------------------------- lamps and sky, worked out once

def light(m, rays=96, reach=14.0, inside=True, power=1.0):
    """Fills m.li with the lamps' light at each corner, and the shade with how much daylight comes in through the openings."""
    import bpy  # brings mathutils with it
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    T = [m.t[i:i + 3] for i in range(0, len(m.t), 3)]
    tree = BVHTree.FromPolygons([Vector(p) for p in m.v], T)
    dirs = []
    for i in range(rays):
        u, w = (i + 0.5) / rays, (i * 0.618034) % 1.0
        r, th = math.sqrt(u), 2 * math.pi * w
        dirs.append((r * math.cos(th), r * math.sin(th), math.sqrt(1 - u)))
    cache = {}
    lamps = [(Vector(c), k) for c, k in m.lamps]
    hid = []
    m.li = [0.0] * len(m.v)
    for i, p in enumerate(m.v):
        n = m.n[i]
        key = (tuple(np.round(p, 3)), tuple(np.round(n, 2)))
        if key not in cache:
            a = unit(np.cross(n, V(0, 0, 1) if abs(n[2]) < 0.9 else V(1, 0, 0)))
            b = np.cross(n, a)
            o = Vector(p + n * 0.02)
            sky = near = 0.0
            for d in dirs:
                w = a * d[0] + b * d[1] + n * d[2]
                hit = tree.ray_cast(o, Vector(w), reach)
                if hit[3] is None:
                    sky += 1.0
                else:
                    near += min(1.0, hit[3] / 1.2)
            sky /= rays; near = sky + near / rays
            got = 0.0
            for c, k in lamps:
                to = c - o
                far = to.length
                cos = max(0.0, to.dot(Vector(n)) / far)
                if cos <= 0:
                    continue
                hit = tree.ray_cast(o, to / far, far - 0.12)
                if hit[3] is None:
                    got += k * cos / (0.6 + far * far)
            cache[key] = (sky, near, got)
        sky, near, got = cache[key]
        if near < 0.3 and n[1] < 0.9:                     # not the floor: there it is the shade under things
            hid.append(i)
        # Lamps, and what the bright walls, floor and ceiling throw back into the corners.
        m.li[i] = max(m.sp[i] - 4.0, min(1.0, power * (got * 1.9 + 0.33 * near ** 0.6 + 0.03)))
        m.co[i] = (min(1.0, 0.05 + 1.15 * sky) if inside else m.co[i][0],) + tuple(m.co[i][1:])
    # A wall's corner that sits behind a picture or a cupboard would smear its dark over the wall: it takes its neighbours' light.
    v, n, li = np.array(m.v), np.array(m.n), np.array(m.li)
    sky_ = np.array([c[0] for c in m.co])
    seen = np.ones(len(v), bool)
    seen[hid] = False
    for i in hid:
        near = seen & (n @ n[i] > 0.99) & (np.abs((v - v[i]) @ n[i]) < 0.01)
        d = np.linalg.norm(v[near] - v[i], axis=1)
        if len(d) and d.min() < 2.0:
            w = 1.0 / (d + 0.2) ** 3
            m.li[i] = float((li[near] * w).sum() / w.sum())
            m.co[i] = (float((sky_[near] * w).sum() / w.sum()),) + tuple(m.co[i][1:])
    return m


def make(fn, rays=96, room=True):
    """Builds, lights and joins one piece. Machines that stand in a room are lit as if in an open, evenly lit one."""
    m = fn()
    if room:
        light(m, rays)
    else:
        m.bake(rays, reach=0.8, ground=False, strength=0.8)
        m.li = [max(m.sp[i] - 4.0, 0.62 * c[0]) for i, c in enumerate(m.co)]
    return m
