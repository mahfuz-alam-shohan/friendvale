"""The smooth outer shape of a car, from a few drawn lines.

x runs forward, y to the side, z up, metres, x = 0 half way between the axles. A car is drawn as eight lines along
its length (from the sill up over the shoulder and the window edge to the middle of the roof) and the outline of nose and
tail. They become a coarse net, and Blender's subdivision makes the smooth skin from it. All details come later
(features.py), so the skin stays free of dents and mirrors the street cleanly.
"""
import bpy
import bmesh
import numpy as np
from scipy.interpolate import PchipInterpolator, CubicSpline


def line(points, soft=True):
    """A curve through (x, value) points; soft goes round, else it never overshoots."""
    p = np.array(sorted(points), float)
    if len(p) == 1:
        return lambda x: np.full_like(np.asarray(x, float), p[0, 1])
    f = PchipInterpolator(p[:, 0], p[:, 1]) if not soft else CubicSpline(p[:, 0], p[:, 1], bc_type="natural")
    return lambda x: f(np.clip(x, p[0, 0], p[-1, 0]))


ROWS = 12   # bottom, sill, door low, door middle, crease, shoulder, glass foot, glass middle, window edge, roof side, roof, middle


def net(c):
    """The coarse net of one half: P[station][row] = x, y, z, and the nose and tail caps."""
    X = np.array(c["stations"], float)
    f = {k: line(v, c.get("soft", {}).get(k, False)) for k, v in c["lines"].items()}
    n = len(X)
    P = np.zeros((n, ROWS, 3))
    for i, x in enumerate(X):
        y5, z5, y8, z8, zc = f["shoulder_y"](x), f["shoulder_z"](x), f["edge_y"](x), f["edge_z"](x), f["mid_z"](x)
        z0 = f["bottom_z"](x)
        yc, zc4 = f["crease_y"](x), f["crease_z"](x)
        y0 = f["bottom_y"](x)
        ym = f["door_y"](x)
        rows = [(y0, z0), (f["sill_y"](x), z0 + (zc4 - z0) * .16), (ym - .004, z0 + (zc4 - z0) * .42), (ym, z0 + (zc4 - z0) * .72), (yc, zc4), (y5, z5)]
        bow = f["glass_bow"](x)
        for t in (.12, .55):
            y, z = y5 + (y8 - y5) * t, z5 + (z8 - z5) * t
            nx, nz = z8 - z5, y5 - y8
            l = max(1e-6, (nx * nx + nz * nz) ** .5)
            b = bow * 4 * t * (1 - t)
            rows.append((y + nx / l * b, z + nz / l * b))
        rows.append((y8, z8))
        crown = f["crown"](x)       # how round the top is across: 1 a circle's arc, higher flatter in the middle
        for t in (.68, .34, 0.):
            rows.append((y8 * t, z8 + (zc - z8) * (1 - t ** crown)))
        for m, (y, z) in enumerate(rows):
            P[i, m] = x, y, z
    # Nose and tail are round seen from above: the last stations bend.
    for end, key in ((1, "nose"), (-1, "tail")):
        e = c[key]
        ramp = np.clip((X * end - e["from"]) / (X.max() * end - e["from"] if end > 0 else -X.min() - e["from"]), 0, 1)
        for i in range(n):
            if ramp[i] <= 0:
                continue
            w = np.abs(P[i, :, 1]) / e["half"]
            P[i, :, 0] += end * ramp[i] ** 1.5 * e["round"] * (1 - np.clip(w, 0, 1.15) ** e["power"])
    caps = []
    for end, key, s in ((1, "nose", n - 1), (-1, "tail", 0)):
        e = c[key]
        prof = line(e["profile"], False)     # z -> how far out the middle is
        rim = P[s]
        cap = np.zeros((6, 7, 3))            # height rows 0..5, across 5..11
        for k in range(6):
            for j in range(7):
                # Across: from the side's row k to the middle, spread as the top edge is.
                even = (1, .885, .75, .60, .42, .21, 0)[j]
                t = even + (rim[5 + j, 1] / rim[5, 1] - even) * (k / 5) ** 3
                z = rim[k, 2] + (rim[5 + j, 2] - rim[5, 2]) * (k / 5) ** 2
                y = rim[k, 1] * t
                w = min(1.15, abs(y) / e["half"])
                x = end * (float(prof(z)) - e["round"] * w ** e["power"])
                if j == 0:
                    x = rim[k, 0]
                if k == 5:
                    x, z = rim[5 + j, 0], rim[5 + j, 2]
                    y = rim[5 + j, 1]
                cap[k, j] = x, y, z
        caps.append(cap)
    return X, P, caps


def shell(c, level=5):
    """The smooth skin of the right half (y >= 0): points and triangles."""
    X, P, (nose, tail) = net(c)
    bm = bmesh.new()
    seen = {}

    def v(p):
        k = tuple(np.round(p, 5))
        if k not in seen:
            seen[k] = bm.verts.new(p)
        return seen[k]
    crease = bm.edges.layers.float.new("crease_edge")
    creases = c.get("creases", {})
    n = len(X)
    for side in (1, -1):
        S = np.array([1, side, 1.])
        def quad(a, b, d, e):
            q = [v(a * S), v(b * S), v(d * S), v(e * S)]
            q = list(dict.fromkeys(q))
            if len(q) > 2:
                try:
                    bm.faces.new(q if side == 1 else q[::-1])
                except ValueError:
                    pass
        for i in range(n - 1):
            for m in range(ROWS - 1):
                quad(P[i + 1, m], P[i, m], P[i, m + 1], P[i + 1, m + 1])
        for cap, flip in ((nose, False), (tail, True)):
            for k in range(5):
                for j in range(6):
                    q = [cap[k, j], cap[k + 1, j], cap[k + 1, j + 1], cap[k, j + 1]]
                    quad(*(q if not flip else q[::-1]))
        for name, spec in creases.items():
            row, x0, x1, w = spec
            for i in range(n - 1):
                if X[i] >= x0 - 1e-3 and X[i + 1] <= x1 + 1e-3:
                    a, b = seen.get(tuple(np.round(P[i, row] * S, 5))), seen.get(tuple(np.round(P[i + 1, row] * S, 5)))
                    e = bm.edges.get((a, b)) if a and b and a is not b else None
                    if e:
                        e[crease] = w
    me = bpy.data.meshes.new("shell")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("shell", me)
    bpy.context.scene.collection.objects.link(o)
    mod = o.modifiers.new("s", "SUBSURF")
    mod.levels = mod.render_levels = level
    mod.boundary_smooth = "PRESERVE_CORNERS"
    dg = bpy.context.evaluated_depsgraph_get()
    m2 = o.evaluated_get(dg).to_mesh()
    V = np.empty(len(m2.vertices) * 3, np.float32)
    m2.vertices.foreach_get("co", V)
    V = V.reshape(-1, 3).astype(float)
    F = np.empty(len(m2.loops), np.int32)
    m2.loops.foreach_get("vertex_index", F)
    F = F.reshape(-1, 4)
    bpy.data.objects.remove(o)
    mid = V[F][:, :, 1].mean(1) > 0
    F = F[mid]
    used = np.unique(F)
    to = np.full(len(V), -1)
    to[used] = np.arange(len(used))
    V, F = V[used], to[F]
    V[np.abs(V[:, 1]) < 1e-4, 1] = 0
    T = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]])
    return V, T


def normals(V, T, mirror=True):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    N = np.zeros_like(V)
    for k in range(3):
        for a in range(3):
            N[:, a] += np.bincount(T[:, k], n[:, a], len(V))
    if mirror:
        N[np.abs(V[:, 1]) < 1e-6, 1] = 0
    return N / np.maximum(1e-12, np.linalg.norm(N, axis=1))[:, None]
