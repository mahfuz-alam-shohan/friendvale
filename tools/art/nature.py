"""Grows the trees, bushes and flower beds from the leaf sheet made by leaves.py.

A tree is a trunk, main limbs and rounded lobes of leaf cards, like a real crown with gaps between
its big branches. Each has a near version, a light far version ("#far") and a flat picture
("#flat") for the far distance. All share two sheets, so a whole wood is one material.

    python3 tools/art/nature.py <folder with leaves.png> <out folder> <folder with the CC0 texture sets>

Vertex data (same file format as the buildings, read by ModelLibrary.cs):
  uv = place in the sheet; layer = how much the wind moves it (0..1); spare = its own rhythm (0..1)
  colour = shade, leaf (1) or wood (0), which way the leaf card faces (two numbers, so the shader can hide cards seen edge-on)
"""
import math, os, random, struct, sys
import numpy as np

CELLS = ["oak", "maple", "linden", "birch", "apple", "poplar", "spruce", "shrub",
         "rose", "lavender", "fern", "rock", "bark_oak", "bark_birch", "bark_pine", "bark_smooth"]
V = lambda *a: np.array(a, float)
UP = V(0, 1, 0)


def unit(a):
    n = np.linalg.norm(a)
    return a / n if n > 1e-9 else UP.copy()


def facing(n):
    """A card's flat direction in two numbers 0..1; front and back count as the same."""
    n = n if n[1] >= 0 else -n; k = np.abs(n).sum(); return n[0] / k * .5 + .5, n[2] / k * .5 + .5


def side_of(d):
    return unit(np.cross(d, UP if abs(d[1]) < .95 else V(1, 0, 0)))


def cell(name, inset=.012):
    i = CELLS.index(name); c, r = i % 4, i // 4
    return ((c + inset) / 4, 1 - (r + 1 - inset) / 4, (c + 1 - inset) / 4, 1 - (r + inset) / 4)


class Plant:
    def __init__(self, name):
        self.name = name; self.v, self.n, self.uv, self.la, self.sp, self.co, self.t = [], [], [], [], [], [], []
        self.centers = []  # leaf cards, for shade

    def vert(self, p, n, uv, wind, phase, leaf):
        self.v.append(tuple(p)); self.n.append(tuple(unit(n))); self.uv.append(uv); self.la.append(wind); self.sp.append(phase); self.co.append([1.0, leaf, 0, 0])
        return len(self.v) - 1

    def limb(self, pts, radii, sides, barkcell, height, seg=1.6):
        u0, v0, u1, v1 = cell(barkcell, .02); rows = []; run = 0.0; flip = 0
        for i, p in enumerate(pts):
            d = unit(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]); a = side_of(d); b = np.cross(d, a)
            vv = v0 if i % 2 == 0 else v1
            row = []
            for q in range(sides + 1):
                t = q / sides * math.tau; o = a * math.cos(t) + b * math.sin(t); u = 1 - abs(2 * q / sides - 1)
                row.append(self.vert(p + o * radii[i], o, (u0 + (u1 - u0) * u, vv), min(1, max(0, p[1] / height)) ** 2 * .35, .5, 0))
            rows.append(row)
        for r0, r1 in zip(rows, rows[1:]):
            for q in range(sides):
                self.t += [r0[q], r0[q + 1], r1[q], r0[q + 1], r1[q + 1], r1[q]]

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
                row.append(self.vert(p, n, (u0 + (u1 - u0) * (x + 1) / 2, vv), min(1, (.35 + .65 * t) * (.25 + .75 * p[1] / height)), phase, 1)); self.co[-1][2:] = facing(nrm)
            rows.append(row)
        for i in range(len(xs) - 1):
            self.t += [rows[0][i], rows[1][i], rows[0][i + 1], rows[0][i + 1], rows[1][i], rows[1][i + 1]]
        self.centers.append(base + d * l * .55)

    def shade(self, reach, k, low=.46):
        """Darker inside and under the crown, light on the outside and top: counts the leaves in the way of the sky."""
        c = np.array(self.centers); v = np.array(self.v)
        if not len(c): return
        for i in range(len(v)):
            d = c - v[i] - np.array([0, .25 * reach, 0]); r = np.linalg.norm(d, axis=1) + 1e-6
            w = np.exp(-(r / reach) ** 2) * np.clip(.35 + d[:, 1] / r, 0, 1.2)
            s = math.exp(-k * w.sum()); s = low + (1 - low) * s
            if not self.co[i][1]: s = max(.42, s) * (.80 if v[i][1] > 1 else .72 + .1 * v[i][1])
            self.co[i][0] = min(1, s)


def sphere_dirs(n, rnd, low=-.35):
    out = []; off = rnd.random() * 9
    for i in range(n):
        y = 1 - (i + .5) / n * (1 - low); r = math.sqrt(max(0, 1 - y * y)); a = i * 2.39996 + off
        out.append(unit(V(r * math.cos(a), y, r * math.sin(a)) + V(*[(rnd.random() - .5) * .45 for _ in range(3)])))
    return out


# height, crown radius, crown bottom, trunk radius, number of lobes, lobe size, leaf card size, cards per lobe, narrowness upward, leaf, bark
KINDS = {
    "oak":    (10.5, 4.6, 2.6, .34, 9, .50, 2.05, 19, .55, "oak", "bark_oak"),
    "maple":  (9.5, 3.6, 2.5, .25, 8, .52, 1.80, 18, .60, "maple", "bark_smooth"),
    "linden": (11.0, 3.3, 2.4, .27, 9, .54, 1.75, 17, .80, "linden", "bark_pine"),
    "birch":  (11.5, 2.6, 2.6, .16, 9, .50, 1.50, 14, .75, "birch", "bark_birch"),
    "apple":  (4.6, 2.3, 1.3, .15, 6, .54, 1.20, 15, .5, "apple", "bark_smooth"),
    "poplar": (14.5, 1.55, 1.6, .24, 11, .72, 1.45, 13, .9, "poplar", "bark_pine"),
}
SHAPES = {"oak": 3, "maple": 3, "linden": 3, "birch": 3, "apple": 2, "poplar": 2, "spruce": 3}


def broadleaf(kind, shape, far):
    H, R, bottom, tr, nl, lobe, card, per, narrow, leaf, barkc = KINDS[kind]
    rnd = random.Random(f"{kind}{shape}"); r = rnd.random
    H *= .92 + .09 * shape; R *= 1.04 - .05 * shape
    p = Plant(f"{kind}{shape}" + ("#far" if far else ""))
    mid = (H + bottom) / 2; crown = (V(0, mid - .1 * H, 0), np.array([R, (H - bottom) / 2, R]))
    # lobes: a ring or two of side lobes, and the top
    lobes = []; turn = r() * 6
    for i in range(nl):
        f = i / (nl - 1); y = bottom + (H - bottom) * (.22 + .60 * f)
        ring = math.sin(math.pi * (.30 + .62 * f)) ** narrow
        a = turn + i * 2.4 + .5 * (r() - .5); out = R * ring * (.60 if i < nl - 1 else .08) * (.85 + .3 * r())
        rad = R * lobe * (.85 + .3 * r()) * (.75 + .35 * ring)
        lobes.append((V(math.cos(a) * out, y, math.sin(a) * out), rad))
    bend = V((r() - .5) * .5, 0, (r() - .5) * .5)
    top = V(bend[0], H * .74, bend[2])
    trunk = [V(0, -.25, 0), V(0, .12, 0), V(*(bend * .12)) + UP * (H * .16), V(*(bend * .5)) + UP * (H * .36), V(*(bend * .8)) + UP * (H * .56), top]
    rad = [tr * 1.55, tr * 1.22, tr * .95, tr * .78, tr * .48, tr * .16]
    def on_trunk(y):
        for a, b in zip(trunk[1:], trunk[2:]):
            if a[1] <= y <= b[1]: return a + (b - a) * ((y - a[1]) / (b[1] - a[1]))
        return trunk[-1]
    if far:
        p.limb([trunk[0], trunk[2], trunk[4]], [tr * 1.3, tr * .9, tr * .45], 5, barkc, H)
    else:
        p.limb(trunk, rad, 8, barkc, H)
        for c, lr in lobes[:-1]:
            y0 = max(bottom * .82, min(H * .66, c[1] - (.35 + .25 * r()) * np.hypot(c[0], c[2]) - .4)); s = on_trunk(y0)
            m = s + (c - s) * .5 + V(0, -.12 * lr, 0)
            br = tr * .36
            p.limb([s, m, s + (c - s) * .85], [br, br * .65, br * .2], 5, barkc, H)
            for _ in range(2):
                e = c + unit(V(r() - .5, .2 + r() * .4, r() - .5) + (c - s) * .3) * lr * .45
                p.limb([m, e], [br * .5, br * .16], 3, barkc, H)
    cards = []
    n = max(4, round(per * .42)) if far else round(per * 2.1); k = 1.5 if far else .68
    for c, lr in lobes:
        phase = r()
        for d in sphere_dirs(n, rnd, -.55):
            size = card * k * (.82 + .36 * r()); reach = lr + card * .15
            tip = c + d * reach * ((.92 + .16 * r()) if far else (.70 + .24 * r())); dd = unit(d + V((r() - .5) * .7, .12 + (r() - .5) * .5, (r() - .5) * .7))
            cards.append((tip - dd * size * .72, dd, size, size, r() * math.pi, leaf, (c, lr), crown, H, (phase + r() * .2) % 1, 0, .38, r() > .5))
    # A few branches at the rim would hang in the air by themselves: keep those that touch the crown.
    mid_ = np.array([b[0] + b[1] * b[3] * .5 for b in cards]); near = np.linalg.norm(mid_[:, None] - mid_[None], axis=2) < card * k * (1.1 if far else 1.0)
    crown_ = near[near.sum(1).argmax()].copy()
    while True:
        grown = near[crown_].any(0) & ((near & crown_).sum(1) >= (1 if far else 3)) | crown_
        if (grown == crown_).all(): break
        crown_ = grown
    for b, keep in zip(cards, crown_):
        if keep: p.card(*b)
    p.shade(R * .36, .19 * (2.0 if far else .476) * 2.2 * (17 / per) * (9 / nl), .40)
    return p


def spruce(shape, far):
    rnd = random.Random(f"spruce{shape}"); r = rnd.random; H = 11.5 + 1.8 * shape; R = 2.7 + .2 * shape
    p = Plant(f"spruce{shape}" + ("#far" if far else "")); bottom = 1.1 + .3 * r(); crown = (V(0, H * .42, 0), np.array([R, H * .55, R]))
    tr = .21
    if far: p.limb([V(0, -.2, 0), V(0, H * .5, 0)], [tr * 1.3, tr * .5], 4, "bark_oak", H)
    else: p.limb([V(0, -.25, 0), V(0, .15, 0), V(0, H * .3, 0), V(0, H * .62, 0), V(0, H * .96, 0)], [tr * 1.5, tr * 1.15, tr * .8, tr * .45, .02], 7, "bark_oak", H)
    tiers = 9 if far else 19
    for i in range(tiers):
        f = i / (tiers - 1); y = bottom + (H * .93 - bottom) * f ** .92; L = (R * (1 - f) ** .82 + .42) * (.9 + .2 * r())
        n = (4 if far else 6) if f < .55 else (3 if far else 5); turn = r() * 6
        for j in range(n):
            a = turn + j / n * math.tau + (r() - .5) * .35; LL = L * (.85 + .3 * r())
            d = V(math.cos(a), -.34 + .62 * f + .12 * (r() - .5), math.sin(a)); b = V(0, y + (r() - .5) * .8 * (1 - f), 0) + V(math.cos(a), 0, math.sin(a)) * .05
            w = LL * (1.15 if far else .82) + .3
            p.card(b, d, w, LL * 1.08, (r() - .5) * 1.5, "spruce", (V(0, y - .5, 0), R), crown, H, r(), 0 if far else -.13, .35, r() > .5)
    # Sprays close round the trunk, so it is never bare from the side.
    for i in range(3 if far else 12):
        y = bottom + (H * .82 - bottom) * i / (3 if far else 12); a = i * 2.4; LL = R * (1 - y / H) * 1.1 + .7; b = V(math.cos(a), 0, math.sin(a)) * (.12 + LL * .16) + V(0, y, 0)
        p.card(b, V(math.cos(a) * .32, 1, math.sin(a) * .32), LL, LL * 1.15, math.pi / 2 if abs(side_of(unit(V(math.cos(a) * .32, 1, math.sin(a) * .32))) @ V(math.cos(a), 0, math.sin(a))) > .7 else 0, "spruce", (V(0, y, 0), 1), crown, H, r(), 0)
    for q in range(2):
        p.card(V(0, H - 1.5, 0), UP, .95, 1.55, q * math.pi / 2 + .3, "spruce", (V(0, H - 2, 0), 1), crown, H, .3, 0)
    p.shade(1.5, .16 * (1.9 if far else 1)); return p


def bush(name, leaf, w, h, n, card, far, seed, seeds=()):
    """A round garden bush, w wide and h high, leaves to the ground."""
    rnd = random.Random(seed); r = rnd.random; p = Plant(name + ("#far" if far else "")); c = V(0, h * .42, 0); crown = (V(0, h * .25, 0), np.array([w / 2, h * .7, w / 2]))
    n = max(5, n // 3) if far else n; k = 1.5 if far else 1
    for i, d in enumerate(sphere_dirs(n, rnd, -.25)):
        size = card * k * (.85 + .3 * r()); tip = c + d * np.array([w / 2, h * .58, w / 2]); dd = unit(d + V((r() - .5) * .5, .55, (r() - .5) * .5)); b = tip - dd * size * .85
        b[1] = max(b[1], -.05)
        p.card(b, dd, size, size, r() * math.pi, leaf, (c, w / 2), crown, h * 1.4, r(), 0 if far else .14, .3, r() > .5)
    p.shade(w * .32, .22 * (2 if far else 1) * 26 / max(n * k, 1), .40); return p


def bed(name, leaf, w, h, n, far, seed, d=.5):
    """A clump of upright cards: lavender, ferns."""
    rnd = random.Random(seed); r = rnd.random; p = Plant(name + ("#far" if far else "")); n = 3 if far else n
    for i in range(n):
        a = i / n * math.pi + .3 * r(); b = V((r() - .5) * d, -.02, (r() - .5) * d) * (0 if far else 1)
        s = V(math.cos(a), 0, math.sin(a)); lean = V((r() - .5) * .35, 1, (r() - .5) * .35)
        u0, v0, u1, v1 = cell(leaf); vs = []
        for t, vv in ((0, v0), (1, v1)):
            for x, u in ((-1, u0), (1, u1)):
                q = b + s * x * w / 2 + lean * h * t; vs.append(p.vert(q, UP + np.array([q[0], 0, q[2]]) * .4, (u, vv), t * .5, r(), 1)); p.co[-1][0] = .62 + .38 * t; p.co[-1][2:] = facing(np.cross(s, lean / np.linalg.norm(lean)))
        p.t += [vs[0], vs[2], vs[1], vs[1], vs[2], vs[3]]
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


def to_mesh(p, mat):
    """Blender mesh of a plant with the game's own normals (z up)."""
    import bpy
    v = np.array(p.v)[:, [0, 2, 1]]; t = np.array(p.t).reshape(-1, 3)[:, ::-1]; me = bpy.data.meshes.new(p.name); me.from_pydata(v.tolist(), [], t.tolist())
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
        o = bpy.data.objects.new(m.name, to_mesh(m, mat)); s.collection.objects.link(o)
        v = np.array(m.v); h = v[:, 1].max() * 1.01; w = max(h / 2, np.abs(v[:, 0]).max() * 2.02); hh = w * 2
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
        out += [bush("shrub0", "shrub", 1.5, 1.2, 26, .85, far, 1), bush("shrub1", "shrub", 1.1, 1.0, 20, .75, far, 2), bush("rosebush", "rose", 1.3, 1.15, 24, .85, far, 3),
                bush("wildbush", "linden", 2.4, 1.9, 32, 1.25, far, 4), bed("lavender", "lavender", .75, .70, 5, far, 5, .35), bed("fern", "fern", 1.0, .75, 5, far, 6, .4)]
    return out


if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]; os.makedirs(dst, exist_ok=True); os.makedirs("/tmp/nat", exist_ok=True)
    models = grow_all() + rocks(os.path.dirname(os.path.abspath(sys.argv[3])) + "/models")
    for m in models: print(m.name, len(m.t) // 3, "triangles", end="; ")
    models += flat_pictures(models, src + "/leaves.png", dst + "/fartrees.png")
    save(dst + "/plants.bytes", models); print("\nsaved", len(models))
