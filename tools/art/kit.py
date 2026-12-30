"""Friendvale model kit: walls with real openings, windows, doors, roofs, porches, posts...

Everything is in the game's own space (metres, x right, y up, z forward; the front of a building
faces -z), written with one texture layer per face (see LAYERS) so a whole building is one mesh with
one material. Shade in corners, under eaves and near the ground is worked out here once by casting
rays (bake), so the phone gets it for free.

Vertex data: position, normal, uv (repeats), layer, spare number, colour (shade, wall paint,
roof paint, accent paint).
"""
import math
import random
import struct

import numpy as np

# Order of the layers in the building texture array (tools/art/pack_layers.py makes it).
LAYERS = ["plaster", "brick", "siding", "claytile", "slate", "shingle", "stone", "wood",
          "paint", "glass", "paving", "asphalt", "cobble", "metal", "palebrick", "hedge",
          "lawn", "planks", "soil", "signs", "concrete", "wornbrick", "tiles", "signs2"]
# Metres one repeat covers.
TILE = dict(plaster=3.0, brick=2.0, siding=1.7, claytile=2.6, slate=2.2, shingle=2.4, stone=2.0, wood=2.0,
            paint=1.5, glass=1.0, paving=2.4, asphalt=5.0, cobble=3.0, metal=1.6, palebrick=2.0, hedge=1.5,
            lawn=4.0, planks=1.6, soil=2.5, signs=1.0, concrete=4.0, wornbrick=2.4, tiles=1.2, signs2=1.0)
NONE, WALL, ROOF, ACCENT = (0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)
UP = np.array([0.0, 1.0, 0.0])


def V(x, y, z):
    return np.array([x, y, z], float)


def unit(v):
    return v / max(np.linalg.norm(v), 1e-9)


def across(n):
    """The direction textures run sideways on a face with this normal (the shader works out the same)."""
    return V(1, 0, 0) if abs(n[1]) > 0.99 else unit(np.cross(n, UP))


class Model:
    detail = 0   # 0: everything, for near; 1: the far version (flat windows, no small parts)

    def __init__(self, name):
        self.name = name
        self.v, self.n, self.uv, self.la, self.sp, self.co, self.t = [], [], [], [], [], [], []
        self.rnd = random.Random(name)

    # ------------------------------------------------------------ basic faces

    def poly(self, pts, normal, layer, tint=NONE, uvs=None, spare=0.0, normals=None, origin=None):
        """A flat convex face. Winding is fixed here, so points may come in either order."""
        pts = [np.asarray(p, float) for p in pts]
        if layer == "glass" and uvs is not None:  # one of four rooms behind the window
            q = int(spare * 4) % 4
            uvs = [((q % 2 + 0.01 + 0.98 * a) / 2, (q // 2 + 0.01 + 0.98 * b) / 2) for a, b in uvs]
        normal = unit(np.asarray(normal, float))
        if np.dot(np.cross(pts[1] - pts[0], pts[2] - pts[0]), normal) < 0:
            pts = pts[::-1]
            uvs = uvs[::-1] if uvs is not None else None
            normals = normals[::-1] if normals is not None else None
        if uvs is None:
            t = across(normal)
            b = V(0, 0, 1) if abs(normal[1]) > 0.99 else np.cross(t, normal)
            o = V(0, 0, 0) if origin is None else origin
            k = TILE[layer]
            uvs = [(np.dot(p - o, t) / k, np.dot(p - o, b) / k) for p in pts]
        s = len(self.v)
        for i, p in enumerate(pts):
            self.v.append(p)
            self.n.append(normal if normals is None else unit(np.asarray(normals[i], float)))
            self.uv.append(uvs[i])
            self.la.append(LAYERS.index(layer))
            self.sp.append(spare)
            self.co.append((1.0,) + tuple(tint))
        for i in range(1, len(pts) - 1):
            self.t += [s, s + i, s + i + 1]

    def grid(self, o, u, w, us, vs, normal, layer, tint=NONE, holes=(), origin=None):
        """A flat face from o, spanning us along u and vs along w, cut at those lines, without the holes."""
        us, vs = sorted(set(round(x, 4) for x in us)), sorted(set(round(x, 4) for x in vs))
        if self.detail:
            us, vs, holes = [us[0], us[-1]], [vs[0], vs[-1]], ()
        for i in range(len(us) - 1):
            for j in range(len(vs) - 1):
                cu, cv = (us[i] + us[i + 1]) / 2, (vs[j] + vs[j + 1]) / 2
                if any(h[0] < cu < h[2] and h[1] < cv < h[3] for h in holes):
                    continue
                self.poly([o + u * us[i] + w * vs[j], o + u * us[i + 1] + w * vs[j],
                           o + u * us[i + 1] + w * vs[j + 1], o + u * us[i] + w * vs[j + 1]],
                          normal, layer, tint, origin=origin)

    def box(self, c, s, layer, tint=NONE, yaw=0.0, skip="", spare=0.0):
        """A box centred at c, size s, turned by yaw degrees. skip: faces to leave out (x X y Y z Z)."""
        a = math.radians(yaw)
        ax, az = V(math.cos(a), 0, -math.sin(a)), V(math.sin(a), 0, math.cos(a))
        self.obox(np.asarray(c, float), ax, UP, az, s, layer, tint, skip, spare)

    def obox(self, c, ax, ay, az, s, layer, tint=NONE, skip="", spare=0.0):
        h = [s[0] / 2, s[1] / 2, s[2] / 2]
        for key, d, u, w, hd, hu, hw in (("X", ax, az, ay, h[0], h[2], h[1]), ("Y", ay, ax, az, h[1], h[0], h[2]),
                                         ("Z", az, ax, ay, h[2], h[0], h[1])):
            for sg, k in ((1, key), (-1, key.lower())):
                if k in skip:
                    continue
                m = c + d * sg * hd
                self.poly([m - u * hu - w * hw, m + u * hu - w * hw, m + u * hu + w * hw, m - u * hu + w * hw],
                          d * sg, layer, tint, spare=spare)

    def beam(self, a, b, w, h, layer, tint=NONE, up=UP, skip="", spare=0.0):
        """A board from a to b, w wide and h high."""
        a, b = np.asarray(a, float), np.asarray(b, float)
        d = unit(b - a)
        side = unit(np.cross(up, d)) if abs(np.dot(up, d)) < 0.99 else V(0, 0, 1)
        self.obox((a + b) / 2, d, unit(np.cross(d, side)), side, (np.linalg.norm(b - a), h, w), layer, tint, skip, spare)

    def tube(self, a, b, ra, rb, sides, layer, tint=NONE, cap=False, arc=(0, 360)):
        a, b = np.asarray(a, float), np.asarray(b, float)
        if self.detail:
            if max(ra, rb) < 0.08:
                return
            sides = min(sides, 5)
        d = unit(b - a)
        s1 = unit(np.cross(d, V(0, 0, 1) if abs(d[2]) < 0.9 else V(1, 0, 0)))
        s2 = np.cross(d, s1)
        L = np.linalg.norm(b - a)
        k = TILE[layer]
        ring = []
        for i in range(sides + 1):
            t = math.radians(arc[0] + (arc[1] - arc[0]) * i / sides)
            ring.append(s1 * math.cos(t) + s2 * math.sin(t))
        for i in range(sides):
            r0, r1 = ring[i], ring[i + 1]
            per = 2 * math.pi * max(ra, rb) / k
            reps = max(1, round(per)) if per > 0.5 else per
            u0, u1 = i / sides * reps, (i + 1) / sides * reps
            self.poly([a + r0 * ra, a + r1 * ra, b + r1 * rb, b + r0 * rb], r0 + r1, layer, tint,
                      [(u0, 0), (u1, 0), (u1, L / k), (u0, L / k)], normals=[r0, r1, r1, r0])
        if cap:
            self.poly([b + r * rb for r in ring[:-1]], d, layer, tint)

    def lathe(self, c, prof, sides, layer, tint=NONE):
        """A round shape about the up axis at c; prof is a list of (radius, height)."""
        c = np.asarray(c, float)
        k = TILE[layer]
        for j in range(len(prof) - 1):
            (r0, y0), (r1, y1) = prof[j], prof[j + 1]
            sl = V(y1 - y0, r0 - r1, 0)
            for i in range(sides):
                t0, t1 = 2 * math.pi * i / sides, 2 * math.pi * (i + 1) / sides
                d0, d1 = V(math.cos(t0), 0, math.sin(t0)), V(math.cos(t1), 0, math.sin(t1))
                n0, n1 = d0 * sl[0] + UP * sl[1], d1 * sl[0] + UP * sl[1]
                pts = [c + d0 * r0 + UP * y0, c + d1 * r0 + UP * y0, c + d1 * r1 + UP * y1, c + d0 * r1 + UP * y1]
                per = max(1, round(2 * math.pi * max(r0, r1) / k))
                uv = [(i / sides * per, y0 / k), ((i + 1) / sides * per, y0 / k), ((i + 1) / sides * per, y1 / k), (i / sides * per, y1 / k)]
                nr = [n0, n1, n1, n0]
                if r0 < 1e-4:
                    pts, uv, nr = pts[1:], uv[1:], nr[1:]
                elif r1 < 1e-4:
                    pts, uv, nr = pts[:3], uv[:3], nr[:3]
                self.poly(pts, n0 + n1, layer, tint, uv, normals=nr)

    # ------------------------------------------------------------ whole-model work

    def mirrored(self, name):
        m = Model(name)
        flip = np.array([-1, 1, 1.0])
        m.v = [p * flip for p in self.v]
        m.n = [p * flip for p in self.n]
        m.uv = [(-u, w) if self.la[i] != LAYERS.index("glass") else (u, w) for i, (u, w) in enumerate(self.uv)]
        m.la, m.sp, m.co = list(self.la), list(self.sp), list(self.co)
        for i in range(0, len(self.t), 3):
            m.t += [self.t[i], self.t[i + 2], self.t[i + 1]]
        return m

    def add(self, other, at=(0, 0, 0), yaw=0.0, scale=1.0):
        a = math.radians(yaw)
        r = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
        s = len(self.v)
        self.v += [r @ (p * scale) + np.asarray(at, float) for p in other.v]
        self.n += [r @ p for p in other.n]
        self.uv += other.uv
        self.la += other.la
        self.sp += other.sp
        self.co += other.co
        self.t += [s + i for i in other.t]

    def bake(self, rays=64, reach=3.0, ground=True, strength=0.85, floor=0.0):
        """Works out how much sky each corner sees and keeps it as shade."""
        import bpy  # brings mathutils with it (pip install bpy)
        from mathutils import Vector
        from mathutils.bvhtree import BVHTree
        vs = [Vector(p) for p in self.v]
        ts = [self.t[i:i + 3] for i in range(0, len(self.t), 3)]
        if ground:
            k = len(vs)
            vs += [Vector((-60, floor, -60)), Vector((60, floor, -60)), Vector((60, floor, 60)), Vector((-60, floor, 60))]
            ts += [[k, k + 1, k + 2], [k, k + 2, k + 3]]
        tree = BVHTree.FromPolygons(vs, ts)
        rnd = random.Random(5)
        dirs = []
        for i in range(rays):
            u, w = (i + 0.5) / rays, (i * 0.618034) % 1.0
            r, th = math.sqrt(u), 2 * math.pi * w
            dirs.append((r * math.cos(th), r * math.sin(th), math.sqrt(1 - u)))
        cache = {}
        for i, p in enumerate(self.v):
            n = self.n[i]
            key = (tuple(np.round(p, 3)), tuple(np.round(n, 2)))
            if key not in cache:
                t = unit(np.cross(n, V(0, 0, 1) if abs(n[2]) < 0.9 else V(1, 0, 0)))
                b = np.cross(n, t)
                o = Vector(p + n * 0.03)
                occ = 0.0
                for d in dirs:
                    hit = tree.ray_cast(o, Vector(t * d[0] + b * d[1] + n * d[2]), reach)
                    if hit[3] is not None:
                        occ += 1.0 - 0.6 * hit[3] / reach
                cache[key] = 1.0 - strength * occ / rays
            c = self.co[i]
            # Roof corners hidden under ridge caps would darken the whole slope: keep roofs open.
            self.co[i] = (max(cache[key], 0.74 if c[2] > 0 else 0.30),) + c[1:]
        return self

    def weld(self):
        """Joins corners that are the same in every way, so the phone handles each once."""
        seen, remap = {}, []
        out = [[] for _ in range(6)]
        for i in range(len(self.v)):
            key = (tuple(np.round(self.v[i], 4)), tuple(np.round(self.n[i], 3)), tuple(np.round(self.uv[i], 4)),
                   self.la[i], round(self.sp[i], 3), tuple(np.round(self.co[i], 2)))
            if key not in seen:
                seen[key] = len(out[0])
                for l, src in zip(out, (self.v, self.n, self.uv, self.la, self.sp, self.co)):
                    l.append(src[i])
            remap.append(seen[key])
        self.v, self.n, self.uv, self.la, self.sp, self.co = out
        t = [remap[i] for i in self.t]
        self.t = []
        for i in range(0, len(t), 3):
            if len({t[i], t[i + 1], t[i + 2]}) == 3:
                self.t += t[i:i + 3]
        return self

    @property
    def tris(self):
        return len(self.t) // 3

    def size(self):
        a = np.array(self.v)
        return a.min(0), a.max(0)


# ---------------------------------------------------------------- walls

class Wall:
    """One straight wall: starts at point a, runs w metres to its right as seen from outside (normal n)."""
    def __init__(self, a, n, w):
        self.a, self.n, self.w = np.asarray(a, float), unit(np.asarray(n, float)), w
        self.u = across(self.n)

    def at(self, u, y, d=0.0):
        return self.a + self.u * u + UP * y + self.n * d


def block_walls(x0, x1, z0, z1, y=0.0):
    """Front, right, back, left walls of a rectangular block (front faces -z)."""
    return dict(front=Wall(V(x0, y, z0), V(0, 0, -1), x1 - x0), right=Wall(V(x1, y, z0), V(1, 0, 0), z1 - z0),
                back=Wall(V(x1, y, z1), V(0, 0, 1), x1 - x0), left=Wall(V(x0, y, z1), V(-1, 0, 0), z1 - z0))


def wall(m, w, h, layer, tint, openings=(), base=0.45, base_layer="stone", corner=None):
    """A wall h high with a stone base and real openings: (u, y, width, height) from the wall's bottom."""
    depth = 0.14
    holes = [(o[0] - o[2] / 2, o[1], o[0] + o[2] / 2, o[1] + o[3]) for o in openings]
    us = [0, w.w] + ([0.5, w.w - 0.5] if w.w > 2 else [])
    k = max(1, round(w.w / 3.2))
    us += [w.w * i / k for i in range(k + 1)]
    us = [u for u in us if not any(a - 0.3 < u < b + 0.3 for a, _, b, _ in holes)] + [x for a in holes for x in (a[0], a[2])] + [0, w.w]
    vs = [base, h, h - 0.45, base + 0.5] + [x for a in holes for x in (a[1], a[3])]
    vs = [v for v in vs if base <= v <= h]
    m.grid(w.a, w.u, UP, us, vs, w.n, layer, tint, holes)
    if base > 0 and m.detail:
        m.poly([w.at(0, 0, 0.04), w.at(w.w, 0, 0.04), w.at(w.w, base, 0.04), w.at(0, base, 0.04)], w.n, base_layer)
    elif base > 0:
        low = [q for q in holes if q[1] < base]
        m.grid(w.at(0, 0, 0.05), w.u, UP, [-0.05, w.w + 0.05] + [x for a in low for x in (a[0], a[2])], [0, base], w.n, base_layer, NONE, low)
        cuts = sorted([-0.05, w.w + 0.05] + [x for a in low for x in (a[0], a[2])])
        for i in range(0, len(cuts), 2):
            m.poly([w.at(cuts[i], base, 0.05), w.at(cuts[i + 1], base, 0.05), w.at(cuts[i + 1], base, 0), w.at(cuts[i], base, 0)], UP + w.n * 0.3, base_layer)
    if m.detail:
        return
    for a in holes:  # the thickness of the wall inside each opening
        for p, q, n in (((a[0], a[1]), (a[0], a[3]), w.u), ((a[2], a[1]), (a[2], a[3]), -w.u),
                        ((a[0], a[3]), (a[2], a[3]), -UP), ((a[0], a[1]), (a[2], a[1]), UP)):
            m.poly([w.at(p[0], p[1], 0), w.at(q[0], q[1], 0), w.at(q[0], q[1], -depth), w.at(p[0], p[1], -depth)], n, layer, tint)
    if corner:
        for u in (0.09, w.w - 0.09):
            m.obox(w.at(u, (h + base) / 2, 0.0), w.u, UP, w.n, (0.2, h - base, 0.06), "paint", NONE, skip="yYz")


def flat_opening(m, w, o, layer, frame, trim):
    """A window or door for the far version: two flat faces on the wall."""
    u, y, wd, hg = o
    t = (trim or 0) + 0.04
    P = lambda a, b, d: w.at(a, b, d)
    m.poly([P(u - wd / 2 - t, y - (0.1 if layer == "glass" else 0), 0.03), P(u + wd / 2 + t, y - (0.1 if layer == "glass" else 0), 0.03), P(u + wd / 2 + t, y + hg + t, 0.03), P(u - wd / 2 - t, y + hg + t, 0.03)], w.n, "paint", frame)
    spare = m.rnd.random() * 0.98 + 0.01
    m.poly([P(u - wd / 2, y, 0.05), P(u + wd / 2, y, 0.05), P(u + wd / 2, y + hg, 0.05), P(u - wd / 2, y + hg, 0.05)], w.n, layer,
           NONE if layer == "glass" or trim == 0.1 else ACCENT, [(0, 0), (1, 0), (1, 1), (0, 1)], spare=spare if layer == "glass" else 0.0)


def window(m, w, o, bars=(2, 2), shutters=False, sill="stone", box=False, trim=0.11, accent_frame=False, head=False):
    """The window that fills opening o = (u, y, width, height): casing, sash bars, glass set back."""
    u, y, wd, hg = o
    fr = ACCENT if accent_frame else NONE
    f = 0.055
    if m.detail:
        flat_opening(m, w, o, "glass", fr, trim)
        return
    # glass (texture: a dim room with curtains; the shader adds the sky's reflection)
    g = -0.085
    spare = m.rnd.random() * 0.98 + 0.01
    m.poly([w.at(u - wd / 2, y, g), w.at(u + wd / 2, y, g), w.at(u + wd / 2, y + hg, g), w.at(u - wd / 2, y + hg, g)], w.n, "glass", NONE,
           [(0, 0), (1, 0), (1, 1), (0, 1)], spare=spare)
    def bar(u0, y0, u1, y1, t, d0, d1):
        c = w.at((u0 + u1) / 2, (y0 + y1) / 2, (d0 + d1) / 2)
        if abs(u1 - u0) > abs(y1 - y0):
            m.obox(c, w.u, UP, w.n, (abs(u1 - u0), t, d1 - d0), "paint", fr, skip="xXz")
        else:
            m.obox(c, w.u, UP, w.n, (t, abs(y1 - y0), d1 - d0), "paint", fr, skip="yYz")
    # sash frame
    bar(u - wd / 2, y + f / 2, u + wd / 2, y + f / 2, f, g, -0.03)
    bar(u - wd / 2, y + hg - f / 2, u + wd / 2, y + hg - f / 2, f, g, -0.03)
    bar(u - wd / 2 + f / 2, y, u - wd / 2 + f / 2, y + hg, f, g, -0.03)
    bar(u + wd / 2 - f / 2, y, u + wd / 2 - f / 2, y + hg, f, g, -0.03)
    for i in range(1, bars[0]):
        x = u - wd / 2 + wd * i / bars[0]
        bar(x, y, x, y + hg, 0.045 if bars[0] > 2 else 0.05, g, -0.05)
    for j in range(1, bars[1]):
        yy = y + hg * j / bars[1]
        bar(u - wd / 2, yy, u + wd / 2, yy, 0.04, g, -0.055)
    # casing around the opening, on the wall
    if trim:
        t = trim
        bar(u - wd / 2 - t / 2, y, u - wd / 2 - t / 2, y + hg, t, -0.01, 0.035)
        bar(u + wd / 2 + t / 2, y, u + wd / 2 + t / 2, y + hg, t, -0.01, 0.035)
        m.obox(w.at(u, y + hg + t * 0.6, 0.02), w.u, UP, w.n, (wd + 2 * t + (0.1 if head else 0), t * 1.2, 0.07), "paint", fr, skip="z")
    if sill:
        m.obox(w.at(u, y - 0.05, 0.06), w.u, UP, w.n, (wd + 2 * trim + 0.12, 0.09, 0.2), sill if sill != "paint" else "paint", NONE, skip="z")
    if shutters:
        sw = min(0.55, wd * 0.46)
        for s in (-1, 1):
            c = w.at(u + s * (wd / 2 + trim + sw / 2 + 0.02), y + hg / 2, 0.03)
            m.obox(c, w.u, UP, w.n, (sw, hg + 0.06, 0.05), "paint", ACCENT, skip="z")
            for q in (-0.25, 0.25):  # raised panels
                m.obox(c + UP * hg * q + w.n * 0.03, w.u, UP, w.n, (sw * 0.7, hg * 0.38, 0.025), "paint", ACCENT, skip="z")
    if box:
        m.obox(w.at(u, y - 0.2, 0.2), w.u, UP, w.n, (wd + 0.1, 0.22, 0.24), "wood", NONE, skip="z")
        m.obox(w.at(u, y - 0.04, 0.2), w.u, UP, w.n, (wd + 0.02, 0.2, 0.26), "hedge", NONE, skip="yz")


def door(m, w, o, style="panel", glass=True, transom=False, double=False, trim=0.13):
    u, y, wd, hg = o
    if m.detail:
        flat_opening(m, w, o, "paint", NONE, trim)
        return
    d = -0.09
    m.poly([w.at(u - wd / 2, y, d), w.at(u + wd / 2, y, d), w.at(u + wd / 2, y + hg, d), w.at(u - wd / 2, y + hg, d)], w.n, "paint", ACCENT)
    leaves = 2 if double else 1
    lw = wd / leaves
    for i in range(leaves):
        c = u - wd / 2 + lw * (i + 0.5)
        if glass:
            gh = hg * (0.62 if style == "shop" else 0.34)
            gy = y + hg - 0.16 - gh
            m.poly([w.at(c - lw * 0.33, gy, d + 0.012), w.at(c + lw * 0.33, gy, d + 0.012), w.at(c + lw * 0.33, gy + gh, d + 0.012), w.at(c - lw * 0.33, gy + gh, d + 0.012)],
                   w.n, "glass", NONE, [(0.3, 0.3), (0.7, 0.3), (0.7, 0.9), (0.3, 0.9)], spare=m.rnd.random() * 0.98 + 0.01)
        else:
            m.obox(w.at(c, y + hg * 0.72, d), w.u, UP, w.n, (lw * 0.66, hg * 0.36, 0.05), "paint", ACCENT, skip="z")
        m.obox(w.at(c, y + hg * 0.27, d), w.u, UP, w.n, (lw * 0.66, hg * 0.36, 0.05), "paint", ACCENT, skip="z")
        m.obox(w.at(c + lw * (0.4 if i == 0 else -0.4), y + hg * 0.47, d + 0.05), w.u, UP, w.n, (0.05, 0.16, 0.06), "metal", NONE, skip="z")
    t = trim
    for s in (-1, 1):
        m.obox(w.at(u + s * (wd / 2 + t / 2), y + hg / 2, 0.015), w.u, UP, w.n, (t, hg, 0.05), "paint", NONE, skip="yYz")
    m.obox(w.at(u, y + hg + t * 0.7, 0.03), w.u, UP, w.n, (wd + 2 * t + 0.08, t * 1.4, 0.09), "paint", NONE, skip="z")


def garage_door(m, w, o):
    u, y, wd, hg = o
    if m.detail:
        flat_opening(m, w, o, "paint", NONE, 0.1)
        return
    d = -0.1
    n = 4
    for i in range(n):
        y0 = y + hg * i / n
        h = hg / n
        m.poly([w.at(u - wd / 2, y0, d), w.at(u + wd / 2, y0, d), w.at(u + wd / 2, y0 + h, d), w.at(u - wd / 2, y0 + h, d)], w.n, "paint", NONE)
        for k in range(4):
            c = u - wd / 2 + wd * (k + 0.5) / 4
            if i == n - 1:
                m.poly([w.at(c - wd * 0.09, y0 + h * 0.22, d + 0.02), w.at(c + wd * 0.09, y0 + h * 0.22, d + 0.02), w.at(c + wd * 0.09, y0 + h * 0.8, d + 0.02), w.at(c - wd * 0.09, y0 + h * 0.8, d + 0.02)],
                       w.n, "glass", NONE, [(0.35, 0.4), (0.65, 0.4), (0.65, 0.7), (0.35, 0.7)], spare=0.0)
            else:
                m.obox(w.at(c, y0 + h / 2, d), w.u, UP, w.n, (wd * 0.2, h * 0.7, 0.045), "paint", NONE, skip="z")
    for s in (-1, 1):
        m.obox(w.at(u + s * (wd / 2 + 0.07), y + hg / 2, 0.015), w.u, UP, w.n, (0.14, hg, 0.05), "paint", NONE, skip="yYz")
    m.obox(w.at(u, y + hg + 0.09, 0.02), w.u, UP, w.n, (wd + 0.3, 0.18, 0.07), "paint", NONE, skip="z")


# ---------------------------------------------------------------- roofs

THICK = 0.13


def gable_roof(m, x0, x1, z0, z1, y, pitch, layer, axis="x", eave=0.5, rake=0.4, gutter=True, wall_layer=None, wall_tint=WALL,
               ends=(True, True), vent=False, cap=True, open_end=(False, False)):
    """Two slopes over the rectangle; the ridge runs along x or z. Fills the end triangles with wall."""
    if axis == "x":
        a0, a1, b0, b1 = x0, x1, z0, z1
        P = lambda a, yy, b: V(a, yy, b)
        A, B = V(1, 0, 0), V(0, 0, 1)
    else:
        a0, a1, b0, b1 = z0, z1, x0, x1
        P = lambda a, yy, b: V(b, yy, a)
        A, B = V(0, 0, 1), V(1, 0, 0)
    half = (b1 - b0) / 2
    mid = (b0 + b1) / 2
    ridge = y + pitch * half
    ea, eb = a0 - (0 if open_end[0] else rake), a1 + (0 if open_end[1] else rake)
    run = half + eave
    n_len = math.hypot(1, pitch)
    k = 1 if m.detail else max(1, round((eb - ea) / 4))
    for s in (-1, 1):
        n = unit(UP + B * s * pitch)
        low = lambda a, t=0.0: P(a, ridge - pitch * run, mid + s * run) + n * t
        top = lambda a, t=0.0: P(a, ridge, mid) + UP * t * n_len
        for i in range(k):
            p, q = ea + (eb - ea) * i / k, ea + (eb - ea) * (i + 1) / k
            wallfrac = half / run
            mid_p = lambda a, t: top(a, t) + (low(a, t) - top(a, t)) * wallfrac
            o = low(ea, THICK)
            m.poly([mid_p(p, THICK), mid_p(q, THICK), top(q, THICK), top(p, THICK)], n, layer, ROOF, origin=o)
            m.poly([low(p, THICK), low(q, THICK), mid_p(q, THICK), mid_p(p, THICK)], n, layer, ROOF, origin=o)
        m.poly([low(ea), low(eb), mid_p(eb, 0), mid_p(ea, 0)], -n, "paint")  # soffit
        if m.detail:
            m.poly([low(ea), low(eb), low(eb, THICK), low(ea, THICK)], B * s, "paint")
            for e, d in ((ea, -A), (eb, A)):
                m.poly([low(e), top(e), top(e, THICK), low(e, THICK)], d, "paint")
            continue
        for e, d in ((ea, -A), (eb, A)):
            m.poly([mid_p(e, 0), top(e), P(e, ridge, mid) - UP * 0.001, mid_p(e, 0) - UP * 0.001], -n, "paint")
            # underside at the rake
            inner = e + (rake if d @ A < 0 else -rake)
            m.poly([mid_p(e, 0), mid_p(inner, 0), top(inner), top(e)], -n, "paint")
            # barge board, cut square at the ridge so the two sides meet cleanly
            t0, t1 = THICK * 0.45 - 0.12, THICK * 0.45 + 0.12
            f, g = d * 0.045, d * -0.01
            c = [low(e, t0), low(e, t1), top(e, t1), top(e, t0)]
            m.poly([p + f for p in c], d, "paint")
            m.poly([p + g for p in c], -d, "paint")
            m.poly([c[0] + f, c[3] + f, c[3] + g, c[0] + g], -n, "paint")
            m.poly([c[1] + f, c[2] + f, c[2] + g, c[1] + g], n, "paint")
            m.poly([c[0] + f, c[1] + f, c[1] + g, c[0] + g], B * s, "paint")
        # fascia and gutter along the eave
        m.beam(low(ea, 0.03) + B * s * 0.02, low(eb, 0.03) + B * s * 0.02, 0.04, 0.2, "paint", NONE)
        if gutter:
            g = lambda a: low(a, 0.05) + B * s * 0.09
            m.tube(g(ea), g(eb), 0.065, 0.065, 5, "metal", NONE)
    if cap and not m.detail:
        m.beam(P(ea - 0.02, ridge + THICK * n_len + 0.02, mid), P(eb + 0.02, ridge + THICK * n_len + 0.02, mid), 0.26, 0.09, layer, ROOF, skip="y")
    if wall_layer:
        for i, (e, d) in enumerate(((a0, -A), (a1, A))):
            if not ends[i]:
                continue
            m.poly([P(e, y, b0), P(e, y, b1), P(e, ridge, mid)], d, wall_layer, wall_tint)
            if vent and not m.detail:
                c = P(e, y + pitch * half * 0.52, mid)
                m.obox(c + d * 0.02, across(d), UP, d, (0.62, 0.62, 0.06), "paint", NONE, skip="z")
                m.obox(c + d * 0.05, across(d), UP, d, (0.44, 0.44, 0.03), "wood", NONE, skip="z")
    return ridge


def hip_roof(m, x0, x1, z0, z1, y, pitch, layer, over=0.55, gutter=True, flat_top=0.0):
    ex0, ex1, ez0, ez1 = x0 - over, x1 + over, z0 - over, z1 + over
    ye = y - 0.02
    wx, wz = ex1 - ex0, ez1 - ez0
    run = min(wx, wz) / 2 - flat_top
    top = ye + 0.14 + pitch * run
    r0, r1 = V(ex0 + run, top, ez0 + run), V(ex1 - run, top, ez0 + run)
    r2, r3 = V(ex1 - run, top, ez1 - run), V(ex0 + run, top, ez1 - run)
    e = [V(ex0, ye + 0.14, ez0), V(ex1, ye + 0.14, ez0), V(ex1, ye + 0.14, ez1), V(ex0, ye + 0.14, ez1)]
    for a, b, c, d, n in ((e[0], e[1], r1, r0, V(0, 1, -pitch)), (e[1], e[2], r2, r1, V(pitch, 1, 0)),
                          (e[2], e[3], r3, r2, V(0, 1, pitch)), (e[3], e[0], r0, r3, V(-pitch, 1, 0))):
        n = V(n[0], 1, n[2])
        pts = [a, b, c] if np.linalg.norm(c - d) < 0.01 else [a, b, c, d]
        m.poly(pts, n, layer, ROOF, origin=a)
        m.beam(a + UP * -0.09, b + UP * -0.09, 0.05, 0.2, "paint", NONE)
        if m.detail:
            continue
        if gutter:
            o = unit(V(n[0], 0, n[2]))
            m.tube(a + o * 0.1 - UP * 0.04, b + o * 0.1 - UP * 0.04, 0.065, 0.065, 5, "metal", NONE)
    for a, b in () if m.detail else ((e[0], r0), (e[1], r1), (e[2], r2), (e[3], r3)):
        m.beam(a + UP * 0.03, b + UP * 0.03, 0.22, 0.09, layer, ROOF, skip="yxX")
    for a, b in () if m.detail else ((r0, r1), (r1, r2), (r2, r3), (r3, r0)):
        if np.linalg.norm(a - b) > 0.05:
            m.beam(a + UP * 0.03, b + UP * 0.03, 0.24, 0.1, layer, ROOF, skip="y")
    if flat_top:
        m.poly([r0, r1, r2, r3], UP, layer, ROOF)
    # soffit: a ring around the walls
    for a, b, c, d in (((ex0, ez0), (ex1, ez0), (x1, z0), (x0, z0)), ((ex1, ez0), (ex1, ez1), (x1, z1), (x1, z0)),
                       ((ex1, ez1), (ex0, ez1), (x0, z1), (x1, z1)), ((ex0, ez1), (ex0, ez0), (x0, z0), (x0, z1))):
        m.poly([V(p[0], ye - 0.05, p[1]) for p in (a, b, c, d)], -UP, "paint")
    return top


def shed_roof(m, x0, x1, z0, z1, y_low, y_high, layer, low_side="front", over=0.45, tint=ROOF, thick=0.16):
    """One slope. low_side: front (-z), back, left (-x) or right."""
    if low_side in ("front", "back"):
        s = 1 if low_side == "front" else -1
        za, zb = (z0, z1) if s == 1 else (z1, z0)
        sl = (y_high - y_low) / (z1 - z0)
        pts = [V(x0 - over, y_low - sl * over, za - s * over), V(x1 + over, y_low - sl * over, za - s * over),
               V(x1 + over, y_high + sl * over, zb + s * over), V(x0 - over, y_high + sl * over, zb + s * over)]
        n = unit(V(0, 1, -s * sl))
    else:
        s = 1 if low_side == "left" else -1
        xa, xb = (x0, x1) if s == 1 else (x1, x0)
        sl = (y_high - y_low) / (x1 - x0)
        pts = [V(xa - s * over, y_low - sl * over, z0 - over), V(xa - s * over, y_low - sl * over, z1 + over),
               V(xb + s * over, y_high + sl * over, z1 + over), V(xb + s * over, y_high + sl * over, z0 - over)]
        n = unit(V(-s * sl, 1, 0))
    up = n * thick
    m.poly([p + up for p in pts], n, layer, tint, origin=pts[0])
    m.poly(pts, -n, "paint")
    c = sum(pts) / 4
    for i in range(4):
        a, b = pts[i], pts[(i + 1) % 4]
        o = np.cross(b - a, n)
        if np.dot(o, (a + b) / 2 - c) < 0:
            o = -o
        m.poly([a, b, b + up, a + up], o, "paint")


def parapet_roof(m, x0, x1, z0, z1, y, h=0.55, layer="paint", tint=NONE, wall_layer="plaster", wall_tint=WALL):
    """A flat roof behind a low wall with a coping."""
    for w in block_walls(x0, x1, z0, z1, y).values():
        m.poly([w.at(0, 0), w.at(w.w, 0), w.at(w.w, h), w.at(0, h)], w.n, wall_layer, wall_tint)
        m.poly([w.at(0, 0.0, -0.25), w.at(w.w, 0.0, -0.25), w.at(w.w, h, -0.25), w.at(0, h, -0.25)], -w.n, wall_layer, wall_tint)
        m.obox(w.at(w.w / 2, h + 0.05, -0.12), w.u, UP, w.n, (w.w + 0.1, 0.1, 0.38), "paint", NONE)
    m.poly([V(x0, y + 0.1, z0), V(x1, y + 0.1, z0), V(x1, y + 0.1, z1), V(x0, y + 0.1, z1)], UP, "paving")


# ---------------------------------------------------------------- parts

def chimney(m, x, z, y0, y1, layer="brick", w=0.75, d=0.6, tint=NONE):
    m.box(V(x, (y0 + y1) / 2, z), (w, y1 - y0, d), layer, tint, skip="yY")
    m.box(V(x, y1 + 0.06, z), (w + 0.16, 0.14, d + 0.16), "stone")
    for s in () if m.detail else (-1, 1):
        m.tube(V(x + s * w * 0.22, y1 + 0.12, z), V(x + s * w * 0.22, y1 + 0.42, z), 0.1, 0.085, 7, "claytile", NONE, cap=True)


def steps(m, x, z, w, h, n=None):
    """Steps going down towards -z from height h at z."""
    n = 1 if m.detail else n or max(1, round(h / 0.16))
    for i in range(n):
        hh = h * (n - i) / (n + 0.0)
        dz = 0.32
        m.box(V(x, hh / 2 - 0.02, z - dz * (i + 0.5)), (w, hh, dz), "stone", NONE, skip="yZ")


def post(m, x, z, y0, y1, kind="square", w=0.16):
    h = y1 - y0
    if m.detail:
        w = 0.4 if kind == "craftsman" else w
        m.box(V(x, y0 + h / 2, z), (w, h, w), "wood" if kind == "timber" else "paint", NONE, skip="yY")
        return
    if kind == "square":
        m.box(V(x, y0 + h / 2, z), (w, h, w), "paint", NONE, skip="yY")
        m.box(V(x, y0 + 0.12, z), (w + 0.08, 0.24, w + 0.08), "paint", NONE, skip="y")
        m.box(V(x, y1 - 0.08, z), (w + 0.08, 0.16, w + 0.08), "paint", NONE, skip="Y")
    elif kind == "round":
        m.tube(V(x, y0, z), V(x, y1, z), w * 0.62, w * 0.5, 10, "paint")
        m.box(V(x, y0 + 0.07, z), (w * 1.6, 0.14, w * 1.6), "paint", NONE, skip="y")
        m.box(V(x, y1 - 0.06, z), (w * 1.6, 0.12, w * 1.6), "paint", NONE, skip="Y")
    elif kind == "craftsman":  # a stone or brick pier with a tapered post
        ph = 0.95
        m.box(V(x, y0 + ph / 2, z), (0.55, ph, 0.55), "stone", NONE, skip="yY")
        m.box(V(x, y0 + ph + 0.04, z), (0.64, 0.09, 0.64), "paint")
        a, b = 0.2, 0.13
        yb, yt = y0 + ph + 0.08, y1
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            d = V(dx, 0, dz)
            s = V(-dz, 0, dx)
            m.poly([V(x, yb, z) + d * a - s * a, V(x, yb, z) + d * a + s * a, V(x, yt, z) + d * b + s * b, V(x, yt, z) + d * b - s * b], d, "paint")
    elif kind == "timber":
        m.box(V(x, y0 + h / 2, z), (w, h, w), "wood", NONE, skip="yY")


def rail(m, a, b, y, h=0.85, step=0.14, layer="paint", tint=NONE):
    """A porch railing between two points at floor height y."""
    a, b = V(a[0], y, a[1]), V(b[0], y, b[1])
    m.beam(a + UP * h, b + UP * h, 0.08, 0.06, layer, tint)
    if m.detail:
        return
    m.beam(a + UP * 0.12, b + UP * 0.12, 0.05, 0.05, layer, tint)
    L = np.linalg.norm(b - a)
    n = max(1, int(L / step))
    d = unit(b - a)
    for i in range(1, n):
        c = a + d * L * i / n + UP * (h + 0.1) / 2
        m.obox(c, d, UP, np.cross(d, UP), (0.035, h - 0.1, 0.035), layer, tint, skip="yYz")


def deck(m, x0, x1, z0, z1, y, layer="wood", tint=NONE):
    m.poly([V(x0, y, z0), V(x1, y, z0), V(x1, y, z1), V(x0, y, z1)], UP, layer, tint)
    for a, b, n in (((x0, z0), (x1, z0), V(0, 0, -1)), ((x1, z0), (x1, z1), V(1, 0, 0)), ((x0, z1), (x0, z0), V(-1, 0, 0)), ((x1, z1), (x0, z1), V(0, 0, 1))):
        m.poly([V(a[0], y, a[1]), V(b[0], y, b[1]), V(b[0], y - 0.16, b[1]), V(a[0], y - 0.16, a[1])], n, "paint")
        m.poly([V(a[0], y - 0.16, a[1]) - n * 0.05, V(b[0], y - 0.16, b[1]) - n * 0.05, V(b[0], 0, b[1]) - n * 0.05, V(a[0], 0, a[1]) - n * 0.05], n, "stone")


# ---------------------------------------------------------------- saving

def save_library(path, models):
    """All models in one file: see ModelLibrary.cs for the reader."""
    with open(path, "wb") as f:
        f.write(b"FVM1")
        f.write(struct.pack("<i", len(models)))
        for m in models:
            nm = m.name.encode()
            f.write(struct.pack("<i", len(nm)) + nm)
            f.write(struct.pack("<ii", len(m.v), len(m.t)))
            f.write(np.array(m.v, "<f4").tobytes())
            f.write(np.array(m.n, "<f4").tobytes())
            f.write(np.array(m.uv, "<f4").tobytes())
            f.write(np.array(list(zip(m.la, m.sp)), "<f4").tobytes())
            f.write((np.clip(np.array(m.co), 0, 1) * 255 + 0.5).astype("u1").tobytes())
            f.write(np.array(m.t, "<u2" if len(m.v) < 65536 else "<u4").tobytes())
