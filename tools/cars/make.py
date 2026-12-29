"""Builds one car: python3 make.py SALOON [out folder]. Writes name.bytes (models) and the two sheets."""
import os
import struct
import sys
import time

import numpy as np

import body as bd
import cabin
import kinds
import sheet as sm
import skin as sk
import solid as so
import wheel as wh

# What a point belongs to (it moves with it) and what kind of thing it is.
BODY, WHEEL_FL, WHEEL_FR, WHEEL_RL, WHEEL_RR, HUB_FL, HUB_FR, HUB_RL, HUB_RR, DOOR_FL, DOOR_FR, DOOR_RL, DOOR_RR, STEER = range(14)
PLAIN, HEAD, TAIL, GLASS, DIALS, SPIN = 0, 1, 2, 3, 4, 5     # on the right side HEAD and TAIL get +8, for the indicators
MIRROR = {WHEEL_FL: WHEEL_FR, WHEEL_RL: WHEEL_RR, HUB_FL: HUB_FR, HUB_RL: HUB_RR, DOOR_FL: DOOR_FR, DOOR_RL: DOOR_RR}


class Mesh:
    """Points with everything the shader needs, gathered piece by piece."""
    def __init__(m):
        m.parts = []

    def add(m, V, T, N, uv, layer=2, kind=PLAIN, bone=BODY, top=False, both=False):
        V, N, uv = np.asarray(V, float), np.asarray(N, float), np.asarray(uv, float)
        n = len(V)
        full = lambda x: np.broadcast_to(np.asarray(x), (n,)).astype(int)
        p = dict(V=V, T=np.asarray(T, int), N=N, uv=uv, layer=full(layer), kind=full(kind), bone=full(bone), top=full(top), flip=np.zeros(n, int))
        m.parts.append(p)
        if both:
            q = dict(p)
            q["V"], q["N"], q["T"] = V * [1, -1, 1], N * [1, -1, 1], p["T"][:, ::-1]
            q["bone"] = np.array([MIRROR.get(b, b) for b in p["bone"]], int) if n else p["bone"]
            q["kind"] = np.where((p["kind"] == HEAD) | (p["kind"] == TAIL), p["kind"] + 8, p["kind"])
            q["flip"] = np.ones(n, int)
            m.parts.append(q)

    def tiles(m, pieces, bone=BODY, both=False, at=(0, 0, 0), turn=None):
        for name, p in pieces.items():
            V, T, N, uv = so.move(p, at, turn)
            m.add(V, T, N, sm.tile_uv(name, uv), 2, PLAIN, bone, both=both)

    def done(m):
        n, out = 0, {}
        for p in m.parts:
            p["T"] = p["T"] + n
            n += len(p["V"])
        for k in m.parts[0]:
            out[k] = np.concatenate([p[k] for p in m.parts])
        # Points used twice become one.
        key = np.concatenate([np.round(out["V"], 4), np.round(out["N"], 2), np.round(out["uv"], 4), out["layer"][:, None], out["kind"][:, None], out["bone"][:, None], out["top"][:, None], out["flip"][:, None]], 1)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        T = inv.ravel()[out["T"]]
        T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 2] != T[:, 0])]
        used, inv = np.unique(T, return_inverse=True)
        out = {k: v[first][used] for k, v in out.items() if k != "T"}
        out["T"] = inv.reshape(-1, 3)
        return out


def flange(V, S, E, deep):
    """Turns edges inwards: a strip from each edge along `deep` (one direction per point)."""
    a, b = E[:, 0], E[:, 1]
    P = np.concatenate([V[a], V[b], V[b] + deep[b], V[a] + deep[a]])
    n = len(E)
    i = np.arange(n)
    T = np.concatenate([np.stack([i + n, i, i + 3 * n], 1), np.stack([i + n, i + 3 * n, i + 2 * n], 1)])
    return P, T


def body_parts(m, car, light, detail):
    """Skin panels, pockets, glass; detail 0 close, 1 further off, 2 far, 3 shadow."""
    c, s, b = car.c, car.sheet, car.b
    V, T, N, S, what, door, half = (light[k] for k in ("V", "T", "N", "S", "what", "door", "half"))
    mid, dirs = V[T].mean(1), S[T].mean(1)
    dirs /= np.linalg.norm(dirs, axis=1)[:, None]
    where = s.which(mid, dirs)
    where = np.where(where == "wrap", np.where(half == 1, "front", "rear"), where)
    # The nose and tail caps always use the way round.
    V = V.copy()
    pockets = {getattr(sk, k.upper()): d for k, d in c.get("pockets", {}).items()}
    glass = np.isin(what, (sk.SIDE_GLASS, sk.WINDSCREEN, sk.REAR_GLASS))
    kinds_ = np.where(glass, GLASS, np.where(what == sk.HEAD_LAMP, HEAD, np.where(what == sk.TAIL_LAMP, TAIL, PLAIN)))
    bones = np.array([BODY, DOOR_FL, DOOR_RL])[door]
    for name, p in s.patch.items():
        for g in np.unique(np.stack([what[where == name], bones[where == name], kinds_[where == name]], 1), axis=0):
            on = (where == name) & (what == g[0]) & (bones == g[1])
            u, inv = np.unique(T[on], return_inverse=True)
            P, Q = V[u].copy(), N[u]
            if detail == 0 and g[0] in pockets:
                P -= S[u] * pockets[g[0]]
            m.add(P, inv.reshape(-1, 3), Q, p.uv(s.flat(V[u], p.way)), p.layer, g[2], g[1], top=name == "top", both=True)
    if detail > 0:
        return
    # Walls of the pockets.
    for w, deep in pockets.items():
        t = T[what == w]
        if not len(t):
            continue
        E = weld_rim(V, t)
        E = E[~((np.abs(V[E[:, 0], 1]) < 1e-4) & (np.abs(V[E[:, 1], 1]) < 1e-4))]
        P, Q = flange(V, S, E[:, ::-1], -S * deep)
        paint = "plastic" if w != sk.PLATE else "paint"
        P, Q, R, uv = so.piece(P, Q, 50)
        m.add(P, Q, R, sm.tile_uv(paint, uv), both=True)
    # Every opening has an edge that is turned in, so panels look as thick as they are.
    for d, bone in ((0, BODY), (1, DOOR_FL), (2, DOOR_RL)):
        t = T[(door == d) & ~np.isin(what, (sk.SIDE_GLASS, sk.WINDSCREEN, sk.REAR_GLASS))]
        if not len(t):
            continue
        E = weld_rim(V, t)
        a, e = V[E[:, 0]], V[E[:, 1]]
        flat = (np.abs(a[:, 1]) < 1e-4) & (np.abs(e[:, 1]) < 1e-4)
        arch = np.zeros(len(E), bool)
        for x in (b.half, -b.half):
            arch |= (np.abs(np.hypot(a[:, 0] - x, a[:, 2] - c["wheel"]) - b.arch) < .012) & (np.abs(np.hypot(e[:, 0] - x, e[:, 2] - c["wheel"]) - b.arch) < .012)
        low = (a[:, 2] < c["floor"] + .06) & (e[:, 2] < c["floor"] + .06) & ~arch
        for on, vec, name in ((arch, np.array([0, -.055, 0.]) + 0 * V, "plastic"), (~arch & ~low & ~flat, -S * .05, "paint" if d else "plastic")):
            if on.any():
                P, Q = flange(V, S, E[on], vec)
                P, Q, R, uv = so.piece(P, Q, 50)
                m.add(P, Q, R, sm.tile_uv(name, uv), bone=bone, both=True)


def weld_rim(V, T):
    """The open edges of a patch, counting points at the same place as one."""
    _, first, inv = np.unique(np.round(V, 5), axis=0, return_index=True, return_inverse=True)
    return first[sk.rim(inv.ravel()[T])]


class Car:
    def __init__(k, name):
        k.c = c = getattr(kinds, name)
        k.b = bd.Body(c, 5).sculpt()
        c.setdefault("floor", k.b.V[:, 2].min())
        k.skin = sk.Skin(k.b)
        k.sheet = sm.Sheet(k.b)

    # ------------------------------------------------------------ wheels

    def wheels(k, m, lod):
        c = k.c
        R, spec = c["wheel"], c["rim"]
        w, r = spec["tyre"], spec["r"]
        for x, bone, hub in ((k.b.half, WHEEL_FL, HUB_FL), (-k.b.half, WHEEL_RL, HUB_RL)):
            at = (x, c["track"] - w / 2, R)
            if lod == 0:
                m.tiles({"tyre": wh.tyre(R, r, w, 26, 3)}, bone, True, at)
                m.tiles(wh.rim(r, w, spec, 26), bone, True, at)
                br = wh.brake(r, 20)
                m.tiles({"disc": br["disc"]}, bone, True, at)
                m.tiles({"caliper": br["caliper"]}, hub, True, at)
                k.disc(m, at, r - .004, w * .5 * .87, SPIN, "blur", bone, 20)
            elif lod < 3:
                seg = 16 if lod == 1 else 10
                m.tiles({"tyre": wh.tyre(R, r, w, seg, 2 if lod == 1 else 1)}, bone, True, at)
                k.disc(m, at, r + .006, w * .5 * .80, PLAIN, "rim", bone, seg)
            else:
                m.tiles({"tyre": wh.tyre(R, r, w, 8, 1)}, BODY, True, at)

    def disc(k, m, at, r, y, kind, art, bone, seg):
        a = np.linspace(0, 2 * np.pi, seg, endpoint=False)
        P = np.concatenate([np.stack([np.cos(a) * r, np.full(seg, y), np.sin(a) * r], 1), [[0, y - .012, 0]]])
        T = np.array([(seg, (i + 1) % seg, i) for i in range(seg)])
        uv = P[:, [0, 2]] / r * .5 * .985 + .5
        x, yy, w, h = sm.ART[art]
        m.add(P + np.array(at), T, np.tile([0, 1., 0], (seg + 1, 1)), sm.art_uv(x, yy, w, h, uv), 2, kind, bone, both=True)

    def rim_art(k):
        """The wheel seen straight on, for distance; and the same whirling."""
        c = k.c
        spec = c["rim"]
        r = spec["r"] + .006
        n = 1024
        parts = wh.rim(spec["r"], spec["tyre"], {**spec}, 64)
        parts["disc"] = wh.brake(spec["r"], 48)["disc"]
        V, T, N, uv, i = [], [], [], [], 0
        for name, (v, t, nn, q) in parts.items():
            tile = sm.tile_uv(name, q)
            V.append(v); T.append(t + i); N.append(nn); uv.append(tile); i += len(v)
        V, T, N, uv = map(np.concatenate, (V, T, N, uv))
        px = np.stack([(V[:, 0] / r / .985 * .5 + .5) * n, (.5 - V[:, 2] / r / .985 * .5) * n], 1)
        f = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])[:, 1] > 1e-9
        g = sm.raster(px, V[:, 1], T[f], np.concatenate([V[:, 1:2], uv, N], 1), n, n)
        # raster gives: depth, u, v, normal
        dep, u, v = g[..., 0], g[..., 1], g[..., 2]
        nx, nz = g[..., 3], g[..., 5]
        on = g[..., 6] > 0
        L = k.sheet
        yy = np.clip(((1 - v) * sm.H).astype(int), 0, sm.H - 1); xx = np.clip((u * sm.W).astype(int), 0, sm.W - 1)
        col, surf = L.col[2][yy, xx].copy(), L.surf[2][yy, xx].copy()
        shade = np.clip(1 - (dep.max() - dep) / .075, 0, 1) ** 1.4 * .9 + .1
        from scipy.ndimage import gaussian_filter
        near = gaussian_filter(np.where(on, dep, dep.max()), 14)
        shade *= np.clip(1 - (near - dep) * 14, .25, 1)
        col[..., :3] *= shade[..., None]
        surf[..., 2] *= shade
        col[~on] = (.01, .01, .01, 0); surf[~on] = (.5, .5, 0, .2)
        surf[..., 0], surf[..., 1] = np.where(on, .5 + nx * .5, .5), np.where(on, .5 + nz * .5, .5)
        half = lambda a: (a[0::2, 0::2] + a[1::2, 0::2] + a[0::2, 1::2] + a[1::2, 1::2]) / 4
        x, y, w, h = sm.ART["rim"]
        L.col[2, y:y + h, x:x + w], L.surf[2, y:y + h, x:x + w] = half(col), half(surf)
        # Whirling: every ring gets its own mean.
        q = np.hypot(*(np.mgrid[0:n, 0:n] - n / 2 + .5)).astype(int)
        def ringed(a):
            return np.stack([(np.bincount(q.ravel(), a[..., j].ravel()) / np.bincount(q.ravel()))[q] for j in range(a.shape[-1])], -1)
        bc, bs = ringed(col), ringed(surf)
        bs[..., :2] = .5
        x, y, w, h = sm.ART["blur"]
        L.col[2, y:y + h, x:x + w], L.surf[2, y:y + h, x:x + w] = half(bc), half(bs)

    # ------------------------------------------------------------ inside

    def inside(k, m):
        c = k.c
        i = c["cabin"]
        for (x, y, z) in i["seats"]:
            m.tiles(cabin.seat(i.get("seat_w", .52), i.get("seat_back", .62), i.get("lean", 20)), at=(x, y, z), both=True)
        if "bench" in i:
            x, z, w, back, lean = i["bench"]
            be = cabin.seat(w * 2, back, lean)
            m.tiles({"leather": be["leather"]}, at=(x, 0, z))
        # dashboard
        dx, dz = i["dash"]
        half = i["dash_half"]
        ys = np.array([-1, -.7, -.33, 0, .33, .7, 1]) * half
        bow = lambda x, y, z: (x - .10 * (abs(y) / half) ** 2.5 * (1 if x > dx + .1 else .35), y, z)
        prof = [(dx + .36, dz - .03), (dx + .12, dz + .012), (dx + .015, dz + .005), (dx - .015, dz - .03), (dx, dz - .075)]
        low = [(dx, dz - .075), (dx + .035, dz - .10), (dx + .03, dz - .135), (dx - .012, dz - .17), (dx, dz - .24), (dx + .10, dz - .34), (dx + .36, dz - .38), (dx + .36, dz - .03)]
        def sheet_of(pr, name):
            P = np.array([[bow(x, y, z) for x, z in pr] for y in ys])
            V, T = so.grid(P)
            f = np.cross(V[T[0, 1]] - V[T[0, 0]], V[T[0, 2]] - V[T[0, 0]])
            if name == "plastic_soft" and f[2] < 0 or name != "plastic_soft" and f[0] > 0:
                T = T[:, ::-1]
            return so.piece(V, T, 38)
        m.tiles({"plastic_soft": sheet_of(prof, "plastic_soft"), "leather": sheet_of(low[:0] + low[3:7], "leather"), "plastic": sheet_of(low[:4], "plastic")})
        d = i["driver"]
        # dials under a small hood, and the screen in the middle
        T = so.turn("y", 14)
        m.tiles({"plastic": so.pillow((.10, .36, .030), .014, 1)}, at=(dx + .015, d, dz + .105))
        m.tiles({"plastic": so.pillow((.05, .34, .125), .012, 1)}, at=(dx + .045, d, dz + .045))
        V, Q, N, uv = cabin.quad((0, .150, -.050), (0, -.150, -.050), (0, -.150, .050), (0, .150, .050))
        x, y, w, h = sm.ART["dials"]
        V, Q, N, uv = so.move((V, Q, N, uv), (dx + .016, d, dz + .046), so.turn("y", -8))
        m.add(V, Q, N, sm.art_uv(x, y, w, h, uv), 2, DIALS)
        m.tiles({"plastic": so.pillow((.022, .30, .185), .009, 1)}, at=(dx - .012, 0, dz + .040), turn=so.turn("y", -8))
        V, Q, N, uv = cabin.quad((0, .140, -.083), (0, -.140, -.083), (0, -.140, .083), (0, .140, .083))
        x, y, w, h = sm.ART["screen"]
        V, Q, N, uv = so.move((V, Q, N, uv), (dx - .0245, 0, dz + .040), so.turn("y", -8))
        m.add(V, Q, N, sm.art_uv(x, y, w, h, uv), 2, DIALS)
        # console with armrest and selector
        z0 = i["floor"]
        m.tiles({"plastic_soft": so.pillow((.62, .20, dz - .30 - z0), .03, 1)}, at=(dx - .22, 0, (z0 + dz - .30) / 2))
        m.tiles({"leather": so.pillow((.34, .20, .07), .03, 1)}, at=(dx - .62, 0, dz - .295))
        m.tiles({"metal_dark": so.pillow((.05, .045, .075), .018, 1)}, at=(dx - .16, 0, dz - .275))
        # steering wheel
        sx, sz, tilt = i["wheel"]
        T = so.turn("y", tilt)
        m.tiles(cabin.steering(), STEER, at=(sx, d, sz), turn=T)
        m.tiles({"plastic": so.tube([(0, 0, 0), (.26, 0, -.01)], .034, 8)}, at=(sx + .02, d, sz), turn=T)
        k.steer = (sx, d, sz, tilt)
        # floor and the wall behind the back seat
        x0, x1 = i["floor_x"]
        V, Q, N, uv = cabin.quad((x0, half, z0), (x0, -half, z0), (x1, -half, z0), (x1, half, z0))
        if N[0, 2] < 0:
            Q, N = Q[:, ::-1], -N
        m.tiles({"carpet": (V, Q, N, uv)})
        if "shelf" in i:
            a, z, e, y = i["shelf"]
            V, Q, N, uv = cabin.quad((a, y, z), (e, y, z + .02), (e, -y, z + .02), (a, -y, z))
            if N[0, 2] < 0:
                Q, N = Q[:, ::-1], -N
            m.tiles({"plastic_soft": (V, Q, N, uv)})
        # inner side of doors, pillars and roof
        S = k.skin
        solid = ~np.isin(S.what, (sk.SIDE_GLASS, sk.WINDSCREEN, sk.REAR_GLASS))
        mid = S.V[S.T].mean(1)
        lx0, lx1 = i["lining"]
        on = solid & (mid[:, 2] > z0 - .02) & (mid[:, 0] > lx0) & (mid[:, 0] < lx1)
        import lighten
        up = mid[:, 2] > np.interp(mid[:, 0], *np.array(sorted(c["lines"]["shoulder_z"])).T) + .03
        part = S.door + 4 * up
        key = S.T + part[:, None] * len(S.V)
        u, inv = np.unique(key[on], return_inverse=True)
        T2, _ = lighten.lighten(S.V[u % len(S.V)], inv.reshape(-1, 3), S.S[u % len(S.V)], i.get("lining_n", 300), .05, .002, even=False, prune=True)
        for p in np.unique(u // len(S.V)):
            t = T2[(u // len(S.V))[T2[:, 0]] == p]
            if not len(t):
                continue
            q, inv = np.unique(t, return_inverse=True)
            o = u[q] % len(S.V)
            deep = .048 if p % 4 == 0 or p >= 4 else .062
            V = S.V[o] - S.S[o] * deep
            uv = V[:, [0, 2]]
            m.tiles({"roof_cloth" if p >= 4 else "plastic_soft": (V, inv.reshape(-1, 3)[:, ::-1], -S.S[o], uv)}, {0: BODY, 1: DOOR_FL, 2: DOOR_RL}[p % 4], True)
        for x, l, bone in i["arms"]:
            y = np.interp(x, *np.array(sorted(c["lines"]["door_y"])).T) - .085
            z = np.interp(x, *np.array(sorted(c["lines"]["shoulder_z"])).T) - .245
            m.tiles({"leather": so.pillow((l, .075, .055), .02, 1)}, {1: DOOR_FL, 2: DOOR_RL}[bone], True, (x, y, z))
            m.tiles({"metal_dark": so.pillow((.10, .02, .022), .008, 1)}, {1: DOOR_FL, 2: DOOR_RL}[bone], True, (x + l * .45, y + .012, z + .13))
        # belt pad under the side windows
        # lamp-dark underside

    # ------------------------------------------------------------ bits outside

    def outside(k, m, lod):
        c, b = k.c, k.b
        z0 = c["floor"]
        ym = c["track"]
        nose, tail = b.V[:, 0].max(), b.V[:, 0].min()
        r = b.arch
        if lod == 0:
            for x, w in ((b.half, 1), (-b.half, 1)):
                deep = c["rim"]["tyre"] + .06
                p = so.lathe([(r + .002, ym - deep), (r + .002, ym - .045)], 14, start=-.12, sweep=np.pi + .24, angle=80)
                V, T, N, uv = p
                T, N = (T[:, ::-1], -N) if (N * (V * [1, 0, 1])).sum() > 0 else (T, N)
                m.tiles({"under": (V, T, N, uv)}, both=True, at=(x, 0, c["wheel"]))
                V, Q, N, uv = cabin.quad((x - r - .02, ym - deep, z0), (x + r + .02, ym - deep, z0), (x + r + .02, ym - deep, c["wheel"] + r), (x - r - .02, ym - deep, c["wheel"] + r))
                if N[0, 1] < 0:
                    Q, N = Q[:, ::-1], -N
                m.tiles({"under": (V, Q, N, uv)}, both=True)
        # A dark floor closes the car from below; it follows the sills between the wheels.
        xs = np.array([tail + .10, tail + .35, -b.half - r, -b.half + r, b.half - r, b.half + r, nose - .30, nose - .08])
        ys = [np.interp(x, *np.array(sorted(c["lines"]["bottom_y"])).T) for x in xs]
        zs = [np.interp(x, *np.array(sorted(c["lines"]["bottom_z"])).T) + .012 for x in xs]
        ys = [min(y, ym - c["rim"]["tyre"] - .05) if j in (2, 3, 4, 5) and False else y for j, y in enumerate(ys)]
        P = np.array([[(x, y, z), (x, -y, z)] for x, y, z in zip(xs, ys, zs)])
        V, T = so.grid(P)
        f = np.cross(V[T[0, 1]] - V[T[0, 0]], V[T[0, 2]] - V[T[0, 0]])
        T = T[:, ::-1] if f[2] > 0 else T
        keep = [t for t in T if not all(abs(abs(V[q, 0]) - b.half) < r + .01 for q in t) or lod > 0]
        m.tiles({"under": so.piece(V, np.array(keep), 80)})
        if lod == 0:
            in_y = ym - c["rim"]["tyre"] - .06
            for x in (b.half, -b.half):
                V, Q, N, uv = cabin.quad((x - r, in_y, z0 + .012), (x + r, in_y, z0 + .012), (x + r, -in_y, z0 + .012), (x - r, -in_y, z0 + .012))
                if N[0, 2] > 0:
                    Q, N = Q[:, ::-1], -N
                m.tiles({"under": (V, Q, N, uv)})
        # door mirrors
        x, y, z = c["mirror"]
        n = 2 if lod == 0 else 1
        sx, sy, sz = c.get("mirror_size", (.13, .20, .125))
        if lod < 2:
            V, T, N, uv = so.pillow((sx, sy, sz), .05, n)
            V = V * np.stack([1 + 0 * V[:, 0], 1 + 0 * V[:, 0], 1 - .25 * (V[:, 1] > 0) * V[:, 1] / sy * 2], 1)
            V[:, 0] -= .35 * np.abs(V[:, 1] + sy / 2)
            m.tiles({"paint": (V, T, N, uv)}, DOOR_FL, True, (x, y, z))
            V, Q, N, uv = cabin.quad((-sx / 2 - .068 + .035, .085, -.045), (-sx / 2 + .001 - .0, -.085, -.050), (-sx / 2 + .001 - .0, -.085, .050), (-sx / 2 - .068 + .035, .085, .040))
            V[:, 0] -= .012
            if N[0, 0] > 0:
                Q, N = Q[:, ::-1], -N
            if lod == 0:
                m.tiles({"mirror": (V, Q, N, uv)}, DOOR_FL, True, (x - .004, y, z))
                m.tiles({"plastic": so.pillow((.07, .13, .028), .012, 1)}, DOOR_FL, True, (x + .01, y - .13, z - .058))
        # number plates
        for (px, pz, face, deep) in c["plates"] if lod < 2 else []:
            w, h = .26, .057
            V, Q, N, uv = cabin.quad((0, -w, -h), (0, w, -h), (0, w, h), (0, -w, h))
            if face < 0:
                V = V * [1, -1, 1]
            n0 = np.cross(V[1] - V[0], V[3] - V[0])
            Q, N = (Q, np.tile([face, 0, 0.], (4, 1))) if n0[0] * face > 0 else (Q[:, ::-1], np.tile([face, 0, 0.], (4, 1)))
            V = V @ so.turn("y", deep).T
            x_, y_, w_, h_ = sm.ART["plate"]
            m.add(V + [px, 0, pz], Q, N @ so.turn("y", deep).T, sm.art_uv(x_, y_, w_, h_, uv), 2, PLAIN)
        for (ex, ey, ez, er) in c.get("pipes", []) if lod == 0 else []:
            V, T, N, uv = so.lathe([(er * .82, -.05), (er * .86, .055), (er, .06), (er, -.03)][::-1], 14, angle=35)
            q = so.turn("z", 90)
            V, N = V @ q.T * [1, 1.5, 1], N @ q.T
            if (N[np.abs(V[:, 0]).argmax()] * [1, 0, 0]).sum() * V[np.abs(V[:, 0]).argmax(), 0] < 0:
                T = T
            m.tiles({"chrome": (V, T, N, uv)}, both=True, at=(ex, ey, ez))
        if c.get("fin") and lod == 0:
            x, z = c["fin"]
            V, T, N, uv = so.sweep([(-.09, 0), (.08, 0), (-.03, .045), (-.075, .055)], [-.016, -.006, .006, .016], lambda x, y, z: (x, y * (1 - z * 12), z), 60)
            m.tiles({"paint": (V, T, N, uv)}, at=(x, 0, z))

    def build(k):
        """All four versions, from close to shadow."""
        out = []
        n = k.c.get("tris", (2500, 760, 230, 110))
        for lod in range(4):
            m = Mesh()
            light = k.skin.light(n[lod], .05, (.005, .004, .003, .001)[lod], doors=lod == 0)
            body_parts(m, k, light, lod)
            k.wheels(m, lod)
            k.outside(m, lod)
            if lod == 0:
                k.inside(m)
            out.append(m.done())
        k.shade(out[0]); k.shade(out[1], out[0]); k.shade(out[2], out[0])
        out[3]["ao"] = np.ones(len(out[3]["V"]))
        return out

    def shade(k, m, near=None):
        """How open to the sky each point is: looks at the car from many sides and counts who sees the point."""
        import moderngl
        ctx = sm._ctx or moderngl.create_standalone_context(backend="egl")
        g = near or m
        V, T = g["V"], g["T"][g["kind"][g["T"][:, 0]] != GLASS]
        T = T[g["kind"][T[:, 0]] != SPIN]
        # the road under the car counts too
        n = len(V)
        V2 = np.concatenate([V, [[-9, -9, 0], [9, -9, 0], [9, 9, 0], [-9, 9, 0]]])
        T2 = np.concatenate([T, [[n, n + 1, n + 2], [n, n + 2, n + 3]]])
        rng = np.arange(160) + .5
        ph, ct = np.pi * (1 + 5 ** .5) * rng, 1 - 2 * rng / 160 * .5 - .0
        D = np.stack([np.cos(ph) * np.sqrt(1 - ct ** 2), np.sin(ph) * np.sqrt(1 - ct ** 2), ct], 1)
        D = np.concatenate([D, D[ct < .6] * [1, 1, -1]])
        size = 1024
        prog = ctx.program(vertex_shader="#version 330\nuniform mat4 M; in vec3 p; void main(){ gl_Position=M*vec4(p,1.); }", fragment_shader="#version 330\nvoid main(){}")
        tex = ctx.depth_texture((size, size))
        fbo = ctx.framebuffer(depth_attachment=tex)
        va = ctx.vertex_array(prog, [(ctx.buffer(V2[T2.ravel()].astype("f4").tobytes()), "3f", "p")])
        P = m["V"] + m["N"] * .006
        got, all_ = np.zeros(len(P)), np.zeros(len(P))
        R = 3.6
        for d in D:
            u = np.cross(d, [0, 0, 1.]) if abs(d[2]) < .95 else np.cross(d, [1., 0, 0])
            u /= np.linalg.norm(u)
            w = np.cross(u, d)
            M = np.eye(4)
            M[0, :3], M[1, :3], M[2, :3] = u / R, w / R, -d / R / 2
            fbo.use(); fbo.clear(depth=1.); ctx.enable(moderngl.DEPTH_TEST); ctx.disable(moderngl.CULL_FACE)
            prog["M"].write(M.T.astype("f4").tobytes())
            va.render()
            z = np.frombuffer(tex.read(), "f4").reshape(size, size)
            q = P @ M[:3, :3].T
            ix, iy = np.clip(((q[:, 0] * .5 + .5) * size).astype(int), 0, size - 1), np.clip(((q[:, 1] * .5 + .5) * size).astype(int), 0, size - 1)
            free = q[:, 2] * .5 + .5 < z[iy, ix] + .0012
            f = np.maximum(0, m["N"] @ d)
            bright = .35 if d[2] < 0 else 1.
            got += f * free * bright; all_ += f * bright
        m["ao"] = np.clip(got / np.maximum(1e-6, all_), 0, 1) ** .8
        for o in (tex, fbo, va, prog): o.release()


def save(path, car, lods):
    """FVC1: per version points, then triangles of the solid part and of the glass."""
    with open(path, "wb") as f:
        f.write(b"FVC1" + struct.pack("<i", len(lods)))
        for m in lods:
            glass = np.isin(m["kind"][m["T"][:, 0]], (GLASS, SPIN))
            order = np.concatenate([m["T"][~glass], m["T"][glass]])
            f.write(struct.pack("<iii", len(m["V"]), int((~glass).sum()) * 3, int(glass.sum()) * 3))
            V = m["V"][:, [1, 2, 0]] * [-1, 1, 1]
            N = m["N"][:, [1, 2, 0]] * [-1, 1, 1]
            f.write((V * 8000).round().astype("<i2").tobytes())
            f.write((np.clip(N, -1, 1) * 127).round().astype("i1").tobytes())
            f.write((np.clip(m["uv"], 0, 1) * 65535).round().astype("<u2").tobytes())
            f.write(np.stack([m["ao"] * 255, m["kind"], m["bone"], m["layer"] + 4 * m["top"] + 8 * m["flip"]], 1).round().astype("u1").tobytes())
            f.write(order[:, ::-1].astype("<u2").tobytes())


if __name__ == "__main__":
    t = time.time()
    k = Car(sys.argv[1])
    out = sys.argv[2] if len(sys.argv) > 2 else "/tmp/cars"
    os.makedirs(out, exist_ok=True)
    lods = k.build()
    for i, m in enumerate(lods):
        g = m["kind"][m["T"][:, 0]] == GLASS
        print(f"{k.c['name']} {i}: {len(m['T'])} triangles ({g.sum()} glass), {len(m['V'])} points")
    save(f"{out}/{k.c['name']}.bytes", k, lods)
    import pickle
    pickle.dump(lods, open(f"{out}/{k.c['name']}.pkl", "wb"))
    if "nosheet" not in sys.argv:
        k.sheet.paint()
        sm.plain(k.sheet)
        k.rim_art()
        sm.save(k.sheet, f"{out}/{k.c['name']}")
    print(f"{time.time() - t:.0f} s")
