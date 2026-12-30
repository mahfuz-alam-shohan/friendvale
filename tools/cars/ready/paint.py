"""One sheet for one car: lays all parts out flat and copies the maker's own detail onto it.

colour   rgb: colour of all that is not bodywork, dark in corners; a: from .5 to 1 how much of the car's own paint shows (also darker in
         corners), .5 none, below .5 clear glass
surface  rg: small bumps (slopes along the sheet), b: how much it mirrors like metal, on lamps how much it shines, a: how smooth it is
"""
import numpy as np
import xatlas
from scipy import ndimage

import light
from trim import Rays, ball

# Lines a few pixels wide: with the maker's own bumps in them they glitter as the car goes by, so gaps lie flat and thin chrome nearly so.
CALM = {"Gap": 0., "Seal": 0., "Frit": 0., "Chrome": .35, "Carbon": .3, "Plastic": .3, "Grille_Frame": .3}
GLOW = {"LED": 1., "LED_Red": 1., "Lamp_Amber": 1., "Projector": .5, "LED_White": 1., "LED_Amber": 1.}


def lay_out(groups, size):
    """groups: name -> (V, T, N, scale). Gives every group its points again with a place on the sheet. A scale may be one number, or one of a
    few for each triangle: what one looks at gets more of the sheet."""
    a, pieces = xatlas.Atlas(), []
    for name, (V, T, N, k) in groups.items():
        k = np.broadcast_to(k, len(T))
        for one in np.unique(k):
            t = T[k == one]
            u, t = np.unique(t, return_inverse=True)
            a.add_mesh((V[u] * one).astype("f4"), t.reshape(-1, 3).astype("u4"), N[u].astype("f4"))
            pieces.append((name, u))
    c, p = xatlas.ChartOptions(), xatlas.PackOptions()
    c.max_cost, c.max_iterations, c.normal_deviation_weight, c.normal_seam_weight, c.straightness_weight, c.roundness_weight = 12., 4, 1.1, .6, 3., .01
    p.resolution, p.padding, p.bruteForce, p.create_image = size, 6, False, False
    lo, hi, best = 60., 1200., None
    for _ in range(9):
        p.texels_per_unit = (lo + hi) / 2
        a.generate(c, p)
        if a.atlas_count == 1 and max(a.width, a.height) <= size:
            lo, best = p.texels_per_unit, p.texels_per_unit
        else:
            hi = p.texels_per_unit
    p.texels_per_unit = best
    a.generate(c, p)
    print("sheet", a.width, a.height, "charts", a.chart_count, "per metre", round(best), "used", round(a.utilization, 2))
    out = {}
    for i, (name, u) in enumerate(pieces):
        V, _, N, _ = groups[name]
        m, f, uv = a[i]
        m = u[m]
        new = V[m], f.astype(int), N[m], uv * [a.width, a.height] / size
        old = out.get(name)
        out[name] = new if old is None else tuple(np.concatenate([o, n + len(old[0]) if q == 1 else n]) for q, (o, n) in enumerate(zip(old, new)))
    return out


def tangents(V, T, N, U):
    """The sheet's two directions on the surface, per point."""
    e1, e2 = V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]
    d1, d2 = U[T[:, 1]] - U[T[:, 0]], U[T[:, 2]] - U[T[:, 0]]
    r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    s = np.sign(r)
    t = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * s[:, None]
    X, side = np.zeros_like(V), np.zeros(len(V))
    for k in range(3):
        for q in range(3):
            X[:, q] += np.bincount(T[:, k], t[:, q], len(V))
        side += np.bincount(T[:, k], s, len(V))
    X -= N * (X * N).sum(1)[:, None]
    X /= np.maximum(1e-12, np.linalg.norm(X, axis=1))[:, None]
    return X, np.where(side < 0, -1., 1.)


def pixels(U, T, size, off=(0., 0.)):
    """Which triangle, and where in it, for every pixel (`off`: looked at that far beside its middle); row 0 is the top (v = 1)."""
    import moderngl
    c = moderngl.create_standalone_context(backend="egl")
    p = c.program(vertex_shader="#version 330\nin vec2 u; in vec3 b; in float i; out vec3 B; flat out float I; void main(){B=b; I=i; gl_Position=vec4(u*2.-1.,0,1);}",
                  fragment_shader="#version 330\nin vec3 B; flat in float I; out vec4 o; void main(){o=vec4(I,B.yz,1);}")
    t = c.texture((size, size), 4, dtype="f4")
    f = c.framebuffer([t])
    f.use(); f.clear(-1, 0, 0, 0)
    u = U[T].reshape(-1, 2) - np.array(off) / size
    b = np.tile(np.eye(3), (len(T), 1))
    d = np.concatenate([u, b, np.repeat(np.arange(len(T)), 3)[:, None]], 1).astype("f4")
    c.vertex_array(p, [(c.buffer(d.tobytes()), "2f 3f 1f", "u", "b", "i")]).render()
    r = np.frombuffer(t.read(), "f4").reshape(size, size, 4)[::-1]
    c.release()
    return r


class Maker:
    """The maker's own surface, asked by rays."""
    def __init__(s, car, node, keep=None, drop=()):
        s.car = car
        s.v, s.n, s.u, s.t, s.m = car.soup(node, keep=keep, drop=drop)
        s.names, s.k = np.unique(s.m, return_inverse=True)
        s.rays = Rays(s.v, s.t)

    def at(s, i, a, b):
        w = np.stack([1 - a - b, a, b], 1)[..., None]
        n = (s.n[s.t[i]] * w).sum(1)
        return n / np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None], (s.u[s.t[i]] * w).sum(1)

    def look(s, O, D, reach):
        """Colour, paint, metal, smooth, normal, glow and depth of what a ray meets, through holes and lenses. glass: clear glass came first."""
        n = len(O)
        col, paint, metal, smooth, N, glow = np.zeros((n, 3)), np.zeros(n), np.zeros(n), np.full(n, .3), -D.copy(), np.zeros(n)
        calm = np.ones(n)
        depth, lens, tint, pane = np.full(n, 9.), np.zeros(n, bool), np.ones((n, 4)), np.full(n, 9.)
        far = np.zeros(n)
        todo = np.arange(n)
        for _ in range(8):
            i, d, a, b = s.rays.hit(O[todo] + D[todo] * far[todo, None], D[todo], 9.)
            ok = i >= 0
            ok &= far[todo] + np.where(ok, d, 0) < reach
            todo, i, d, a, b = todo[ok], i[ok], d[ok], a[ok], b[ok]
            if not len(todo):
                break
            dist = far[todo] + d
            q, uv = s.at(i, a, b)
            q = np.where((q * D[todo]).sum(1, keepdims=True) > 0, -q, q)
            go = np.zeros(len(todo), bool)
            for k in np.unique(s.k[i]):
                name = s.names[k]
                M = s.car.mats[name]
                j = np.flatnonzero(s.k[i] == k)
                w = todo[j]
                P = M.get("pbrMetallicRoughness", {})
                rgba = np.array(P.get("baseColorFactor", (1, 1, 1, 1)))
                if name.startswith("Glass"):
                    pane[w] = np.minimum(pane[w], dist[j]); go[j] = True
                    continue
                if name.startswith("Lens"):
                    lens[w] = True; go[j] = True
                    first = tint[w, 3] == 1
                    tint[w[first], :3] = rgba[:3]; tint[w[first], 3] = 1 - rgba[3]
                    N[w] = np.where(first[:, None], q[j], N[w])
                    continue
                c = np.tile(rgba[:3], (len(j), 1))
                if "baseColorTexture" in P:
                    I = s.car.picture(P["baseColorTexture"]["index"])
                    x, y = uv[j, 0] % 1 * I.shape[1], uv[j, 1] % 1 * I.shape[0]
                    t = I[y.astype(int) % I.shape[0], x.astype(int) % I.shape[1]]
                    if M.get("alphaMode") == "MASK":
                        go[j] = t[:, 3] < .5
                    lin = np.where(t[:, :3] <= .04045, t[:, :3] / 12.92, ((t[:, :3] + .055) / 1.055) ** 2.4)
                    c = c * (lin)
                is_paint = name.startswith(light.PAINT)
                col[w] = 0. if is_paint else c
                paint[w] = is_paint
                metal[w] = 0 if is_paint else P.get("metallicFactor", 1.)
                smooth[w] = .97 if is_paint else 1 - P.get("roughnessFactor", 1.)
                glow[w] = GLOW.get(name, 0.)
                calm[w] = CALM.get(name, 1.)
                k2 = ~lens[w]
                N[w[k2]] = q[j][k2]
                depth[w] = dist[j]
            depth[todo[go]] = 9.
            far[todo] = dist + .0004
            todo = todo[go]
        gone = depth > 8
        for x, z in ((col, .004), (paint, 0), (metal, 0), (glow, 0), (smooth, .2)):
            x[gone] = z
        l = lens
        clear = tint[l, 3:]
        dark = np.where(glow[l][:, None] > 0, 1., .85)
        col[l] = col[l] * clear * dark * np.where(tint[l, :1] > tint[l, 1:2] * 3, np.maximum(tint[l, :3], .02) ** .5, 1.) + tint[l, :3] * (1 - clear) * np.where(tint[l, :1] > tint[l, 1:2] * 3, .8, .12)
        metal[l] *= .5
        smooth[l] = .97
        return dict(col=col, paint=paint, metal=metal, smooth=smooth, N=N, glow=glow, calm=np.where(lens, 1., calm), depth=depth, pane=pane, lens=lens)


def corners(blockers, P, N, rays, reach, ground=0.):
    """How open to the air a point is, 0 to 1. The ground counts as half open."""
    out = np.zeros(len(P))
    B = ball(rays * 2)
    total = np.zeros(len(P))
    for d in B:
        w = (N * d).sum(1)
        i = np.flatnonzero(w > .02)
        h, *_ = blockers.hit(P[i] + N[i] * .002, np.tile(d, (len(i), 1)), reach)
        light_ = .45 if d[1] < -.05 and ground is not None else 1.
        out[i] += w[i] * (h < 0) * light_
        total[i] += w[i]
    return out / np.maximum(total, 1e-6)


def srgb(x):
    x = np.clip(x, 0, 1)
    return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)


def spread(n):
    """n places round a pixel's middle, evenly spread, with how much each counts: a soft filter instead of a hard box, so that edges come out smooth."""
    k = np.arange(1, n + 1)
    p = np.stack([(k * .7548776662) % 1, (k * .5698402910) % 1], 1) * 1.7 - .85
    return p, np.exp(-(p ** 2).sum(1) / (2 * .42 ** 2))


def paint(parts, makers, size, looks=24):
    """parts: name -> (V, T, N, U); makers: name -> (Maker, start above the surface, reach, blockers for corners, corner reach)."""
    colour, surface = np.zeros((size, size, 4), np.float32), np.zeros((size, size, 4), np.float32)
    whole = np.zeros((size, size), bool)
    clear = {}
    for name, (V, T, N, U) in parts.items():
        mk, up, reach, blockers, cr = makers[name]
        X, side = tangents(V, T, N, U)
        acc, cnt, o_at = np.zeros((size * size, 9)), np.zeros(size * size), None
        for off, much in zip(*spread(looks)):
            r = pixels(U, T, size, off)
            y, x = np.nonzero(r[..., 0] >= 0)
            i, w1, w2 = r[y, x, 0].astype(int), r[y, x, 1], r[y, x, 2]
            w = np.stack([1 - w1 - w2, w1, w2], 1)[..., None]
            P, n = (V[T[i]] * w).sum(1), (N[T[i]] * w).sum(1)
            n /= np.linalg.norm(n, axis=1)[:, None]
            tx = (X[T[i]] * w).sum(1)
            tx -= n * (tx * n).sum(1)[:, None]
            tx /= np.maximum(1e-9, np.linalg.norm(tx, axis=1))[:, None]
            ty = np.cross(n, tx) * side[T[i, 0]][:, None]
            s = mk.look(P + n * up, -n, up + reach)
            # Clear glass: a pane near the surface with nothing close behind.
            pane = (np.abs(s["pane"] - up) < .03) & (s["depth"] > s["pane"] + .012)
            d = np.maximum((s["N"] * n).sum(1), .25)
            bump = np.stack([(s["N"] * tx).sum(1) / d, (s["N"] * ty).sum(1) / d], 1).clip(-1, 1)
            bump[pane] = 0
            a = np.where(pane, -1., s["paint"])
            col = np.where(pane[:, None], (.0052, .008, .0103), s["col"])
            smooth, metal = np.where(pane, .98, s["smooth"]), np.where(pane, 0, np.where(s["glow"] > 0, s["glow"], s["metal"] * .9))
            if name in ("int", "steer"):      # inside, there is little to mirror
                smooth, metal = np.minimum(smooth, .5), metal * .55
            if name in ("ext", "away"):
                bump *= s["calm"][:, None]
            # Lamps say so with their own mark: only what shines keeps a high "mirror" there.
            at = y * size + x
            data = np.concatenate([col, a[:, None], bump, metal[:, None], smooth[:, None], s["lens"][:, None]], 1)
            for c in range(9):
                acc[:, c] += np.bincount(at, data[:, c] * much, size * size)
            cnt += np.bincount(at, minlength=size * size) * much
            if o_at is not None:
                continue
            # Corners, on one pixel in four.
            q = np.flatnonzero((y % 2 == 0) & (x % 2 == 0))
            H = P[q] + n[q] * up - n[q] * np.minimum(s["depth"][q], up + .02)[:, None]
            o = corners(blockers, H, n[q], 40, cr)
            o[pane[q]] = 1
            o_at = o, y[q] // 2, x[q] // 2
        o, y, x = o_at
        small = size // 2
        ao, have = np.zeros((small, small)), np.zeros((small, small))
        ao[y, x], have[y, x] = o, 1
        g = lambda z: ndimage.gaussian_filter(z, .8)
        ao = g(ao) / np.maximum(g(have), 1e-3)
        idx = ndimage.distance_transform_edt(g(have) < .02, return_distances=False, return_indices=True)
        ao = ao[tuple(idx)]
        ao = ndimage.zoom(ao, 2, order=1, grid_mode=True, mode="nearest")
        k = (cnt > 0).reshape(size, size)
        m = acc[k.ravel()] / cnt[k.ravel()][:, None]
        shade = (ao[k] * .92 + .08)[:, None]
        colour[k] = np.concatenate([m[:, :3] * shade, np.where(m[:, 3:4] > 0, m[:, 3:4] * shade, m[:, 3:4])], 1)
        surface[k] = m[:, 4:8] * np.concatenate([np.ones((k.sum(), 2)), np.clip(shade * 1.25, 0, 1), np.ones((k.sum(), 1))], 1)
        whole |= k
        clear[name] = ((acc[:, 3] / np.maximum(cnt, 1e-9)).reshape(size, size), k)
    # Pull the colours out past the edges, so that smaller versions stay clean.
    colour[..., 3] = colour[..., 3] * .5 + .5
    idx = ndimage.distance_transform_edt(~whole, return_distances=False, return_indices=True)
    return colour[tuple(idx)], surface[tuple(idx)], clear


def panes(U, T, clear, size):
    """Triangles with any clear glass in them."""
    a, k = clear
    r = pixels(U, T, size)
    i = r[..., 0].astype(int)
    m = (i >= 0) & k & (a < -.02)
    return np.bincount(i[m], minlength=len(T)) > 0
