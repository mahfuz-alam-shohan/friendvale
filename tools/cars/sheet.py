"""The painted sheet of a car: three layers of 2048 x 1024, one picture for colour and one for the surface.

colour  rgb: colour, or how bright the paint is; a: 1 where the car's own paint shows. On lamps a says which light it is:
        .33 daylight and tail light, .66 indicator, 1 main beam or reversing light. On glass a says how closed it is.
surface rg: small bumps (slopes along the two directions of the sheet), b: how much it mirrors, a: how smooth it is
Layer 0: front half of the way round the car, and the windows' side. Layer 1: rear half, and the car from above.
Layer 2: wheel, number plate, dials, and one small tile for every plain material.
"""
import os
import sys

import moderngl
import numpy as np
from PIL import Image, ImageDraw, ImageFont

import flat

W, H = 2048, 1024
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../art/fonts/Inter-SemiBold.otf")
_ctx = None


def raster(xy, depth, T, A, w, h):
    """Draws triangles flat into a picture of numbers: A per point; the highest depth wins. Row 0 is the top. Last channel: 1 where drawn."""
    global _ctx
    if _ctx is None:
        _ctx = moderngl.create_standalone_context(backend="egl")
    c = _ctx
    A = np.concatenate([A, np.zeros((len(A), 6 - A.shape[1]))], 1) if A.shape[1] < 6 else A
    p = c.program(vertex_shader="""#version 330
        in vec3 p; in vec3 a; in vec3 b; out vec3 A; out vec3 B; void main(){ A=a; B=b; gl_Position=vec4(p,1.); }""",
        fragment_shader="""#version 330
        in vec3 A; in vec3 B; layout(location=0) out vec4 o; layout(location=1) out vec4 q; void main(){ o=vec4(A,1.); q=vec4(B,1.); }""")
    t = [c.texture((w, h), 4, dtype="f4") for _ in range(2)]
    f = c.framebuffer(t, c.depth_renderbuffer((w, h)))
    f.use(); f.clear(0, 0, 0, 0)
    c.enable(moderngl.DEPTH_TEST); c.disable(moderngl.CULL_FACE)
    z = depth - depth.min()
    z = 1 - 2 * z / max(1e-9, z.max()) * .999
    d = np.concatenate([(xy[:, :1] / w) * 2 - 1, (xy[:, 1:] / h) * 2 - 1, z[:, None], A], 1).astype("f4")
    va = c.vertex_array(p, [(c.buffer(d[T.ravel()].tobytes()), "3f 3f 3f", "p", "a", "b")])
    va.render()
    out = [np.frombuffer(x.read(), "f4").reshape(h, w, 4) for x in t]
    for x in (*t, f, va, p): x.release()
    return np.concatenate([out[0][..., :3], out[1][..., :3], out[0][..., 3:]], 2)


class Patch:
    def __init__(s, layer, x, y, w, h, way, a0, b1, k):
        s.layer, s.x, s.y, s.w, s.h, s.way, s.a0, s.b1, s.k = layer, x, y, w, h, way, a0, b1, k

    def px(s, ab):
        return np.stack([(ab[:, 0] - s.a0) * s.k, (s.b1 - ab[:, 1]) * s.k], 1)

    def uv(s, ab):
        p = s.px(ab)
        return np.stack([(p[:, 0] + s.x) / W, 1 - (p[:, 1] + s.y) / H], 1)


class Pen:
    """Colour, surface and height of one patch while it is painted."""
    def __init__(p, n):
        p.c = np.tile(np.array([1., 1., 1., 1.]), (n, 1))
        p.s = np.tile(np.array([.045, .96]), (n, 1))
        p.h = np.zeros(n)

    def lay(p, m, rgb=None, a=None, mirror=None, smooth=None, h=None):
        i = np.flatnonzero(m > 0) if isinstance(m, np.ndarray) else slice(None)
        w = m[i] if isinstance(m, np.ndarray) else m
        def mix(arr, k, v):
            v = v[i] if isinstance(v, np.ndarray) and len(v) == len(p.c) else v
            arr[i, k] = arr[i, k] * (1 - w) + np.asarray(v) * w
        if rgb is not None:
            for k in range(3): mix(p.c, k, rgb[:, k] if isinstance(rgb, np.ndarray) and rgb.ndim == 2 else rgb[k])
        if a is not None: mix(p.c, 3, a)
        if mirror is not None: mix(p.s, 0, mirror)
        if smooth is not None: mix(p.s, 1, smooth)
        if h is not None: mix(p.h, slice(None), h) if False else p.h.__setitem__(i, p.h[i] * (1 - w) + (h[i] if isinstance(h, np.ndarray) else h) * w)


BLACK = (.02, .02, .022)


class Sheet:
    def __init__(s, body):
        s.b, s.c = body, body.c
        s.col = np.zeros((3, H, W, 4), np.float32)
        s.surf = np.zeros((3, H, W, 4), np.float32)
        s.surf[..., :2] = .5
        b, V = s.b, body.V
        z0, z1 = V[:, 2].min() - .01, s.c["wrap_top"]
        L = b.round_len
        split = b.s_side(s.c["split"])
        k = min(2036 / (split + .10), 2036 / (L - split + .10), 612 / (z1 - z0))
        gx0, gx1, gz0, gz1 = s.c["green"]
        kg = min(2036 / (gx1 - gx0), 390 / (gz1 - gz0))
        kt = min(2036 / (V[:, 0].max() - V[:, 0].min() + .02), 390 / (V[:, 1].max() + .02))
        s.patch = {
            "front": Patch(0, 6, 6, 2036, 614, "round", -.012, z1, k),
            "rear": Patch(1, 6, 6, 2036, 614, "round", split - .06, z1, k),
            "green": Patch(0, 6, 628, 2036, 390, "back", -gx1, gz1, kg),
            "top": Patch(1, 6, 628, 2036, 390, "roof", -V[:, 0].max() - .01, .012, kt),
        }
        s.split = split

    def flat(s, V, way):
        if way == "back":
            return np.stack([-V[:, 0], V[:, 2]], 1)
        if way == "roof":
            return np.stack([-V[:, 0], -V[:, 1]], 1)
        return s.b.flat(V, way)

    def which(s, V, S):
        """Which patch a face belongs to, from its middle and smooth direction."""
        gx0, gx1, _, _ = s.c["green"]
        belt = np.interp(V[:, 0], *np.array(sorted(s.c["lines"]["shoulder_z"])).T)
        up = V[:, 2] > belt + .012
        top = (S[:, 2] > .64) | (up & (np.abs(S[:, 0]) > np.abs(S[:, 1])) & (V[:, 0] < gx1 + .3) & (V[:, 2] > s.c["wrap_top"] - .03))
        green = ~top & up & (S[:, 1] > .45) & (V[:, 0] > gx0 + .01) & (V[:, 0] < gx1 - .01)
        w = np.where(top, "top", np.where(green, "green", "wrap"))
        return w

    def paint(s):
        V, T, N, S = s.b.V, s.b.T, s.b.N, s.b.smooth_n
        for name, p in s.patch.items():
            ab = s.flat(V, p.way)
            depth = V[:, 2] if name == "top" else V[:, 1] if name == "green" else -V[:, 2] * 0 + np.hypot(V[:, 0] / 2, V[:, 1])
            fn = S[T].mean(1)
            keep = fn[:, 2] > .02 if name == "top" else fn[:, 1] > .1 if name == "green" else fn[:, 2] < .93
            t = T[keep]
            if name in ("front", "rear"):
                t = t[np.ptp(ab[t][:, :, 0], axis=1) < .1]
            r = raster(p.px(ab), depth, t, np.concatenate([V, S], 1), p.w, p.h)
            ok = r[..., 6].ravel() > 0
            P, Q = r[..., :3].reshape(-1, 3)[ok].astype(float), r[..., 3:6].reshape(-1, 3)[ok].astype(float)
            pen = Pen(len(P))
            s.draw(pen, P, Q, 1 / p.k)
            c, u, h = np.zeros((p.h * p.w, 4)), np.zeros((p.h * p.w, 2)), np.zeros(p.h * p.w)
            c[:, :3], c[:, 3] = 1, 1
            u[:] = (.045, .96)
            c[ok], u[ok], h[ok] = pen.c, pen.s, pen.h
            h = h.reshape(p.h, p.w)
            gx = np.gradient(h, 1 / p.k, axis=1)
            gy = -np.gradient(h, 1 / p.k, axis=0)
            edge = ~ok.reshape(p.h, p.w)
            gx[edge], gy[edge] = 0, 0
            y, x = slice(p.y, p.y + p.h), slice(p.x, p.x + p.w)
            s.col[p.layer, y, x] = c.reshape(p.h, p.w, 4)
            s.surf[p.layer, y, x, 0] = .5 - .5 * np.clip(gx, -1, 1)
            s.surf[p.layer, y, x, 1] = .5 - .5 * np.clip(gy, -1, 1)
            s.surf[p.layer, y, x, 2:] = u.reshape(p.h, p.w, 2)

    # ------------------------------------------------------------------ what is painted on the skin

    def draw(s, pen, P, N, px):
        b, c = s.b, s.c
        inside = lambda d, grow=0.: np.clip(.5 - (d - grow) / px, 0, 1)
        band = lambda d, w: np.clip(.5 - (np.abs(d) - w / 2) / px, 0, 1)
        D = lambda n: b.dist(n, P, N, .12)
        has = lambda n: n in c["shapes"]
        # Gaps between panels: dark in the middle, edges rolled in.
        def gap(d, w=.0038):
            w = max(w, px * 1.3)
            pen.h -= .0035 * np.exp(-(d / (w * .9)) ** 2)
            pen.lay(np.exp(-(d / (w * 1.9)) ** 2) * .55, (.30, .30, .30))
            pen.lay(band(d, w), (.012, .012, .014), 0., .01, .2)
        if has("low"):
            pen.lay(inside(D("low")), (.035, .035, .038), 0., .03, .45)
        for n in ("front_door", "rear_door", "bonnet", "boot", "flap"):
            if has(n):
                gap(D(n))
        for way, pts, w in c.get("seams", []):
            gap(flat.distance(b.flat(P, way), np.array(pts, float), closed=False, reach=.1) + (~b.apply_way(way, P, N)) * 9., w)
        # Door handles that lie flush in the door.
        for (x, z, l, h) in c.get("handles", []):
            d = flat.distance(b.flat(P, "side"), flat.outline([(x - l / 2, z - h / 2, h * .48), (x + l / 2, z - h / 2 + .004, h * .48), (x + l / 2, z + h / 2 + .004, h * .48), (x - l / 2, z + h / 2, h * .48)]), reach=.1)
            d = np.where(P[:, 1] > .5, d, 9)
            pen.h -= .004 * np.exp(-(np.maximum(d, 0) / .008) ** 2) * (d > 0)
            pen.lay(np.exp(-(d / .006) ** 2) * .5, (.35, .35, .35))
            pen.lay(band(d, .003), BLACK, 0., .01, .2)
        # Windows: black surround, a bright strip along it, the pillar between the doors.
        g = D("side_glass")
        trim = c.get("trim", (.55, .56, .58, .55, .85))
        pen.lay(inside(g, .024), BLACK, 0., .045, .93)
        pen.h += .002 * np.exp(-((g - .024) / .003) ** 2)
        if trim:
            t = c.get("trim_from", -9.)
            z = inside(np.abs(g - .018) - .0055) * (P[:, 2] > t)
            pen.lay(z, trim[:3], 0., trim[3], trim[4])
        pen.lay(inside(g), (.05, .055, .06), .0, .05, .98)
        pen.lay(inside(g) * (1 - flat.soft(-g, .004, .012)), BLACK, 1., .045, .9)
        if has("pillar"):
            d = D("pillar")
            pen.lay(inside(d) * inside(g, .006), BLACK, 0., .05, .97)
        for n in ("front_door", "rear_door"):
            if has(n):
                d = D(n)
                pen.lay(band(d, .004) * inside(g, .02), (.004, .004, .004), None, .01, .2)
        for n, low in (("windscreen", 1), ("rear_glass", 0)):
            if not has(n):
                continue
            d = D(n)
            pen.lay(np.exp(-(np.maximum(d, 0) / .006) ** 2) * (d > 0) * .8, BLACK, 0., .02, .4)
            pen.lay(inside(d), (.05, .055, .06), .0, .05, .98)
            # The black rim printed on the glass runs out in dots.
            wide = .045
            fade = np.clip((-d - wide * .7) / (wide * .5), 0, 1)
            dots = (np.sin(P[:, 1] * 2 * np.pi / .012) * np.sin(P[:, 0] * 2 * np.pi / .012) * .5 + .5)
            closed = np.where(-d < wide * .7, 1., np.where(fade < 1, (dots > fade) * 1., 0.))
            pen.lay(inside(d) * closed, BLACK, 1., .045, .97)
            if not low:
                heat = band(((P[:, 0] + 10) % .034) - .017, .0022) * inside(d, -.05)
                pen.lay(heat * .55, (.10, .045, .03), .55, .04, .8)
        for (p, q, w) in c.get("wipers", []):
            d = flat.distance(P[:, :2], np.array([p, q], float), closed=False, reach=.1) + (N[:, 2] < .3) * 9.
            pen.h += .010 * np.clip(1 - np.abs(d) / w, 0, 1)
            pen.lay(np.exp(-(d / (w * 1.8)) ** 2) * .5, BLACK)
            pen.lay(band(d, w), (.016, .016, .018), 1., .03, .4)
        s.lamps(pen, P, N, px, inside, band, D)
        s.openings(pen, P, N, px, inside, band, D)

    def lamps(s, pen, P, N, px, inside, band, D):
        b, c = s.b, s.c
        d = D("head_lamp")
        ab = b.flat(P, "round")
        lay = c["lamp"]
        m = inside(d)
        pen.lay(np.exp(-(np.maximum(d, 0) / .005) ** 2) * (d > 0) * .85, BLACK, 0., .02, .3)
        # Deep dark housing with fine steps, brighter towards the top edge of each step.
        step = ((ab[:, 1] * 1.0 + ab[:, 0] * .12) % .013) / .013
        base = .022 + .05 * step ** 3
        pen.lay(m, np.stack([base, base, base * 1.08], 1), 0., .05, .98)
        for (x, z, r) in lay["eyes"]:
            q = np.hypot(ab[:, 0] - x, ab[:, 1] - z) - r + (d > .02) * 9
            ring = inside(q, .006)
            sq = np.hypot(ab[:, 0] - x, ab[:, 1] - z) / r
            pen.lay(ring, (.30, .31, .33), 0., .5, .9)
            pen.lay(inside(q, .0015), (.01, .01, .012), 0., .05, .98)
            lens = .16 + .55 * np.clip(1 - np.hypot(ab[:, 0] - x + r * .3, ab[:, 1] - z - r * .35) / (r * .9), 0, 1) ** 1.5 + .25 * np.clip(sq - .75, 0, 1) * 3 * (ab[:, 1] < z)
            pen.lay(inside(q, -.002), np.stack([lens * .86, lens * .95, lens * 1.05], 1), 1., .06, .98)
        for line, w in lay["day"]:
            q = flat.distance(ab, np.array(line, float), closed=False, reach=.1) + (d > .0) * 9
            pen.lay(band(q, w + .007), (.10, .10, .11), 0., .05, .97)
            pen.lay(band(q, w), (.86, .88, .90), .33, .05, .97)
        for line, w in lay.get("blink", []):
            q = flat.distance(ab, np.array(line, float), closed=False, reach=.1) + (d > .0) * 9
            pen.lay(band(q, w), (.62, .42, .22), .66, .05, .97)
        pen.lay(m * (1 - flat.soft(-d, .0015, .004)), BLACK, 0., .05, .97)

        d = D("tail_lamp")
        ab = b.flat(P, "tail")
        lay = c["tail_light"]
        m = inside(d)
        pen.lay(np.exp(-(np.maximum(d, 0) / .005) ** 2) * (d > 0) * .85, BLACK, 0., .02, .3)
        rib = .5 + .5 * np.cos(ab[:, 0] * 2 * np.pi / .007)
        pen.lay(m, np.stack([.16 + .05 * rib, .006 + .004 * rib, .010 + .004 * rib], 1), 0., .05, .98)
        for line, w in lay["glow"]:
            q = flat.distance(ab, np.array(line, float), closed=False, reach=.1) + (d > 0) * 9
            pen.lay(band(q, w + .006), (.05, .004, .006), 0.)
            pen.lay(band(q, w), (.86, .05, .05), .33)
        for line, w in lay.get("blink", []):
            q = flat.distance(ab, np.array(line, float), closed=False, reach=.1) + (d > 0) * 9
            pen.lay(band(q, w), (.60, .33, .16), .66)
        for line, w in lay.get("back", []):
            q = flat.distance(ab, np.array(line, float), closed=False, reach=.1) + (d > 0) * 9
            pen.lay(band(q, w), (.62, .60, .60), 1.)
        pen.lay(m * (1 - flat.soft(-d, .0015, .004)), BLACK, 0.)

    def openings(s, pen, P, N, px, inside, band, D):
        b, c = s.b, s.c
        ab = b.flat(P, "round")
        for n, look in c["grids"].items():
            if n not in c["shapes"]:
                continue
            d = D(n)
            frame = look.get("frame")
            if frame:
                w, rgb, mirror, smooth = frame
                f = inside(np.abs(d - w / 2) - w / 2)
                pen.h += .004 * np.clip(1 - np.abs(d - w / 2) / (w / 2), 0, 1) ** .5 * (np.abs(d - w / 2) < w / 2)
                pen.lay(f, rgb, 0., mirror, smooth)
                pen.lay(band(d - w, .002), BLACK, 0., .01, .2)
            m = inside(d)
            u, v = ab[:, 0], ab[:, 1]
            kind, p = look["kind"], look.get("size", .03)
            if kind == "slats":
                t = ((v / p) % 1.)
                bar = np.clip((t - .45) / .55, 0, 1)
                lit = np.where(t > .45, .03 + .10 * bar, .006)
                hh = np.where(t > .45, .006 * np.sin(np.pi * bar), -.006)
                pen.lay(m, np.stack([lit, lit, lit * 1.04], 1), 0., np.where(t > .45, look.get("mirror", .05), .0), .85)
            elif kind == "mesh":
                q = p * .62
                a = (u / p + v / q) % 1.; e = (u / p - v / q) % 1.
                wire = np.maximum(np.clip(1 - np.abs(a - .5) / .16, 0, 1), np.clip(1 - np.abs(e - .5) / .16, 0, 1))
                lit = .005 + .075 * wire
                hh = .005 * wire - .004
                pen.lay(m, np.stack([lit, lit, lit * 1.05], 1), 0., .05 * wire, .8)
            else:
                hh = np.zeros(len(P))
                pen.lay(m, look.get("rgb", (.03, .03, .032)), 0., .035, .5)
            pen.h = pen.h * (1 - m) + hh * m
            # Shade from the opening's rim.
            pen.lay(m * np.exp(-(np.maximum(-d, 0) / .02) ** 1.2) * .75, (.004, .004, .004))
        for x, z, r in c.get("badges", []):
            pass


TILES = {   # name: tile (x, y), colour, mirror, smooth, grain, bumps
    "paint": ((8, 4), (1, 1, 1), .045, .96, 0, 0), "chrome": ((9, 4), (.80, .81, .83), .85, .97, 0, 0), "mirror": ((10, 4), (.75, .78, .82), .95, 1., 0, 0),
    "rim_face": ((11, 4), (.62, .63, .65), .55, .80, .02, .01), "rim_dark": ((12, 4), (.075, .076, .08), .10, .7, .01, .01), "rim_metal": ((13, 4), (.45, .46, .48), .5, .78, .02, .01),
    "disc": ((14, 4), (.34, .33, .32), .5, .62, .05, .05), "caliper": ((15, 4), (.50, .05, .04), .05, .8, .02, .02), "tyre": ((8, 5), (.030, .030, .032), .02, .28, .01, .06),
    "plastic": ((9, 5), (.040, .041, .044), .03, .42, .01, .05), "plastic_soft": ((10, 5), (.060, .060, .064), .025, .30, .01, .08), "leather": ((11, 5), (.30, .19, .12), .035, .48, .03, .14),
    "leather_dark": ((12, 5), (.045, .045, .048), .035, .50, .01, .14), "carpet": ((13, 5), (.040, .040, .043), .0, .05, .03, .12), "roof_cloth": ((14, 5), (.52, .51, .49), .0, .08, .02, .05),
    "metal_dark": ((15, 5), (.20, .205, .215), .35, .7, .01, 0), "under": ((8, 6), (.012, .012, .013), .0, .1, .004, 0), "rubber": ((9, 6), (.018, .018, .019), .02, .3, .004, .02),
    "wood": ((10, 6), (.20, .11, .06), .045, .80, .04, .02), "belt": ((11, 6), (.03, .03, .032), .01, .2, .01, .1),
}


def tile_uv(name, uv):
    """UV in metres or anything else, fitted into the material's tile."""
    (x, y) = TILES[name][0]
    lo, hi = uv.min(0), uv.max(0)
    k = min(.8 / max(1e-6, (hi - lo).max()), 1.4)
    q = (uv - lo) * k + .1
    return np.stack([(x + q[:, 0]) * 128 / W, 1 - (y + 1 - q[:, 1]) * 128 / H], 1)


def art_uv(x, y, w, h, uv):
    return np.stack([(x + uv[:, 0] * w) / W, 1 - (y + (1 - uv[:, 1]) * h) / H], 1)


ART = {"rim": (0, 0, 512, 512), "blur": (512, 0, 512, 512), "plate": (1024, 0, 512, 112), "dials": (1024, 128, 384, 128), "screen": (1408, 128, 256, 160), "badge": (1700, 0, 128, 128)}


def plain(s, accent=None):
    """Layer 2: tiles, number plate, dials, screen."""
    rng = np.random.default_rng(7)
    col, surf = s.col[2], s.surf[2]
    col[..., 3] = 0
    surf[..., 2:] = (.03, .4)
    yy, xx = np.mgrid[0:128, 0:128] / 128.
    def noise(n, k):
        g = rng.random((k, k))
        im = Image.fromarray((g * 255).astype("u1")).resize((n, n), Image.BICUBIC)
        return np.asarray(im) / 255. - .5
    cols = {**{k: v[1] for k, v in TILES.items()}, **s.c.get("colours", {})}
    for name, ((tx, ty), _, mirror, smooth, grain, bump) in TILES.items():
        rgb = cols[name]
        y, x = slice(ty * 128, ty * 128 + 128), slice(tx * 128, tx * 128 + 128)
        g = noise(128, 64) * .6 + noise(128, 16) * .4
        t = np.array(rgb)[None, None] * (1 + g[..., None] * grain * 6)
        if name == "wood":
            t *= (1 + .35 * np.sin((yy * 9 + noise(128, 5) * 2.2) * 2 * np.pi)[..., None])
        if name == "disc":
            t *= 1 + .12 * np.sin(xx * 2 * np.pi * 12)[..., None]
        col[y, x, :3] = t
        col[y, x, 3] = 1. if name == "paint" else 0.
        f = noise(128, 48)
        surf[y, x, 0] = .5 + np.gradient(f)[1] * bump * 2.2
        surf[y, x, 1] = .5 + np.gradient(f)[0] * bump * 2.2
        surf[y, x, 2], surf[y, x, 3] = mirror, smooth

    def put(name, im, mirror, smooth, a=0.):
        x, y, w, h = ART[name]
        q = np.asarray(im.resize((w, h), Image.LANCZOS)).astype(float) / 255
        col[y:y + h, x:x + w, :3] = q[..., :3] ** 1.0
        col[y:y + h, x:x + w, 3] = q[..., 3] if q.shape[-1] == 4 else a
        surf[y:y + h, x:x + w, 2:] = (mirror, smooth)
    # The plate: Friendvale's own.
    im = Image.new("RGB", (1536, 336), (236, 236, 230)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((10, 10, 1525, 325), 34, outline=(30, 62, 48), width=10)
    big, small = ImageFont.truetype(FONT, 210), ImageFont.truetype(FONT, 44)
    d.text((768, 190), s.c["plate"], font=big, fill=(24, 44, 38), anchor="mm")
    d.text((768, 48), "FRIENDVALE", font=small, fill=(24, 60, 46), anchor="mm")
    put("plate", im, .04, .5)
    # Dials: two rings and a small map between them. a = 1 glows a little at night.
    im = Image.new("RGBA", (1536, 512), (8, 9, 11, 0)); d = ImageDraw.Draw(im)
    f1, f2 = ImageFont.truetype(FONT, 130), ImageFont.truetype(FONT, 34)
    for cx, txt, unit, frac in ((300, "0", "km/h", .02), (1236, "P", "ECO", .3)):
        d.arc((cx - 210, 46, cx + 210, 466), 135, 405, fill=(70, 78, 88, 200), width=16)
        d.arc((cx - 210, 46, cx + 210, 466), 135, 135 + 270 * frac, fill=(120, 215, 235, 255), width=18)
        for i in range(11):
            a = np.radians(135 + 27 * i); q = (cx + 176 * np.cos(a), 256 + 176 * np.sin(a)); r = (cx + 158 * np.cos(a), 256 + 158 * np.sin(a))
            d.line((*q, *r), fill=(190, 198, 206, 255), width=6)
        d.text((cx, 240), txt, font=f1, fill=(238, 242, 246, 255), anchor="mm")
        d.text((cx, 340), unit, font=f2, fill=(150, 160, 170, 255), anchor="mm")
    d.rounded_rectangle((560, 90, 976, 430), 30, fill=(20, 26, 30, 160))
    d.line((600, 390, 720, 270, 800, 300, 930, 140), fill=(120, 215, 235, 255), width=16, joint="curve")
    put("dials", im, .05, .95)
    im = Image.new("RGBA", (1024, 640), (14, 18, 22, 120)); d = ImageDraw.Draw(im)
    for i in range(6):
        d.line((0, 80 + 110 * i, 640, 10 + 130 * i), fill=(44, 54, 60, 160), width=22)
        d.line((60 + 120 * i, 0, 10 + 130 * i, 640), fill=(44, 54, 60, 160), width=18)
    d.line((90, 640, 200, 380, 420, 330, 560, 60), fill=(110, 205, 225, 255), width=20, joint="curve")
    d.ellipse((180, 350, 230, 400), fill=(240, 244, 248, 255))
    d.rectangle((660, 0, 1024, 640), fill=(22, 26, 32, 140))
    d.text((842, 120), "14:20", font=ImageFont.truetype(FONT, 104), fill=(238, 242, 246, 255), anchor="mm")
    d.text((842, 210), "Friendvale", font=ImageFont.truetype(FONT, 44), fill=(150, 165, 176, 255), anchor="mm")
    for i in range(2):
        d.rounded_rectangle((700, 290 + 160 * i, 984, 420 + 160 * i), 26, fill=(38, 46, 54, 180))
    put("screen", im, .05, .96)


def save(s, path):
    col = np.clip(s.col.reshape(3 * H, W, 4), 0, 1)
    sr = np.where(col[..., :3] <= .0031308, col[..., :3] * 12.92, 1.055 * np.maximum(col[..., :3], 1e-9) ** (1 / 2.4) - .055)
    Image.fromarray((np.concatenate([sr, col[..., 3:]], 2) * 255 + .5).astype("u1"), "RGBA").save(path + "_colour.png")
    q = np.clip(s.surf.reshape(3 * H, W, 4), 0, 1)
    q = (q[0::2, 0::2] + q[1::2, 0::2] + q[0::2, 1::2] + q[1::2, 1::2]) / 4
    Image.fromarray((q * 255 + .5).astype("u1"), "RGBA").save(path + "_surface.png")
