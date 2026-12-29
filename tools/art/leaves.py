"""Draws the leaf, grass and flower pictures that trees and plants use, from photographed leaves.

Every cell of the tree sheet is one small leafy branch, built in 3D from cut-out photos of real
leaves and rendered with soft light, so a few flat cards on a tree read as hundreds of leaves.

    python3 tools/art/leaves.py <folder with the CC0 texture sets> <out folder>
"""
import math, os, random, sys
import numpy as np
import bpy
from mathutils import Matrix, Vector
from PIL import Image
from scipy.ndimage import uniform_filter

TEX, OUT, WORK = sys.argv[1], sys.argv[2], "/tmp/nat"
ONLY = set(sys.argv[3].split(",")) if len(sys.argv) > 3 else None

# Tree sheet, 4 x 4 cells of 512 px. Rows count from the top. Must match nature.py.
TREE_CELLS = ["oak", "maple", "linden", "birch", "apple", "poplar", "spruce", "shrub",
              "rose", "lavender", "fern", "rock", "bark_oak", "bark_birch", "bark_pine", "bark_smooth"]
# Ground sheet, 4 x 2 cells of 512 px.
GROUND_CELLS = ["grass", "tallgrass", "white", "yellow", "purple", "red", "blue", "clover"]


def pieces(name, least=2500):
    """Boxes (u0, v0, u1, v1, w/h) of the separate leaves in a leaf photo."""
    from scipy import ndimage
    a = np.asarray(Image.open(f"{TEX}/{name}/alpha.jpg").convert("L")) > 110
    lab, n = ndimage.label(ndimage.binary_dilation(a, iterations=3))
    out = []
    for s in ndimage.find_objects(lab):
        y, x = s
        if (y.stop - y.start) * (x.stop - x.start) < least: continue
        H, W = a.shape
        out.append((x.start / W, 1 - y.stop / H, x.stop / W, 1 - y.start / H, (x.stop - x.start) / (y.stop - y.start)))
    return out


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"; s.cycles.samples = 24; s.cycles.use_denoising = False
    s.cycles.max_bounces = 6; s.cycles.transparent_max_bounces = 40
    s.render.film_transparent = True
    s.render.threads_mode = "FIXED"; s.render.threads = 4
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.62
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); s.collection.objects.link(cam); s.camera = cam
    cam.data.type = "ORTHO"
    return s, cam


def sun(s, direction, power):
    l = bpy.data.lights.new("s", "SUN"); l.energy = power; l.angle = 0.3
    o = bpy.data.objects.new("s", l); s.collection.objects.link(o)
    o.rotation_mode = "QUATERNION"; o.rotation_quaternion = Vector(direction).to_track_quat("-Z", "Y")


def leaf_mat(name, tint=(1, 1, 1), sat=1.0, val=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    t = m.node_tree; t.nodes.clear(); L = t.links.new
    img = t.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(f"{TEX}/{name}/albedo.jpg")
    al = t.nodes.new("ShaderNodeTexImage"); al.image = bpy.data.images.load(f"{TEX}/{name}/alpha.jpg"); al.image.colorspace_settings.name = "Non-Color"
    hsv = t.nodes.new("ShaderNodeHueSaturation"); hsv.inputs["Saturation"].default_value = sat; hsv.inputs["Value"].default_value = val
    mul = t.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1
    mul.inputs[7].default_value = (*tint, 1)
    att = t.nodes.new("ShaderNodeAttribute"); att.attribute_name = "col"
    mul2 = t.nodes.new("ShaderNodeMix"); mul2.data_type = "RGBA"; mul2.blend_type = "MULTIPLY"; mul2.inputs[0].default_value = 1
    dif = t.nodes.new("ShaderNodeBsdfDiffuse"); tr = t.nodes.new("ShaderNodeBsdfTranslucent"); add = t.nodes.new("ShaderNodeMixShader"); add.inputs[0].default_value = 0.35
    tp = t.nodes.new("ShaderNodeBsdfTransparent"); mix = t.nodes.new("ShaderNodeMixShader"); out = t.nodes.new("ShaderNodeOutputMaterial")
    step = t.nodes.new("ShaderNodeMath"); step.operation = "GREATER_THAN"; step.inputs[1].default_value = 0.45
    L(img.outputs[0], hsv.inputs["Color"]); L(hsv.outputs[0], mul.inputs[6]); L(mul.outputs[2], mul2.inputs[6]); L(att.outputs[0], mul2.inputs[7])
    L(mul2.outputs[2], dif.inputs[0]); L(mul2.outputs[2], tr.inputs[0]); L(dif.outputs[0], add.inputs[1]); L(tr.outputs[0], add.inputs[2])
    L(al.outputs[0], step.inputs[0]); L(step.outputs[0], mix.inputs[0]); L(tp.outputs[0], mix.inputs[1]); L(add.outputs[0], mix.inputs[2]); L(mix.outputs[0], out.inputs[0])
    return m


def flat_mat(name):
    m = bpy.data.materials.new(name); m.use_nodes = True
    t = m.node_tree; b = t.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.8
    a = t.nodes.new("ShaderNodeAttribute"); a.attribute_name = "col"; t.links.new(a.outputs[0], b.inputs["Base Color"])
    return m


class Cards:
    def __init__(self): self.v, self.uv, self.f, self.col = [], [], [], []

    def leaf(self, box, base, along, across, bend, col, along_u=False, flip=False):
        """A leaf from its stalk (base) to its tip, folded a little along the middle rib."""
        u0, v0, u1, v1, _ = box
        n = along.cross(across).normalized()
        k = len(self.v)
        for j in range(4):
            t = j / 3
            mid = base + along * t - n * bend * t * t * along.length
            for i in (-1, 0, 1):
                self.v.append(mid + across * (0.5 * i) + n * (0.12 * abs(i) * across.length))
                s = (i + 1) / 2; tt = 1 - t if flip else t
                self.uv.append((u0 + (u1 - u0) * tt, v0 + (v1 - v0) * s) if along_u else (u0 + (u1 - u0) * s, v0 + (v1 - v0) * tt))
                self.col.append((*col, 1))
        for j in range(3):
            for i in range(2):
                a = k + j * 3 + i; self.f.append((a, a + 1, a + 4, a + 3))

    def tube(self, pts, r0, r1, col, sides=5):
        k = len(self.v)
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            a = d.orthogonal().normalized(); b = d.cross(a); r = r0 + (r1 - r0) * i / (len(pts) - 1)
            for q in range(sides):
                t = q / sides * math.tau; self.v.append(p + (a * math.cos(t) + b * math.sin(t)) * r); self.uv.append((0, 0)); self.col.append((*col, 1))
        for i in range(len(pts) - 1):
            for q in range(sides):
                a, b = k + i * sides + q, k + i * sides + (q + 1) % sides; self.f.append((a, b, b + sides, a + sides))

    def poly(self, pts, col):
        k = len(self.v)
        for p in pts: self.v.append(p); self.uv.append((0, 0)); self.col.append((*col, 1))
        self.f.append(tuple(range(k, k + len(pts))))

    def add(self, s, mat, name="o"):
        if not self.v: return
        me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uv = me.uv_layers.new(name="uv"); c = me.color_attributes.new("col", "FLOAT_COLOR", "POINT")
        for l in me.loops: uv.data[l.index].uv = self.uv[l.vertex_index]
        for i, q in enumerate(self.col): c.data[i].color = q
        me.materials.append(mat); s.collection.objects.link(bpy.data.objects.new(name, me))


def shoot(s, path, w=512, h=512):
    s.render.resolution_x, s.render.resolution_y = w, h
    s.render.filepath = path; s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
    s.render.resolution_percentage = 100
    bpy.ops.render.render(write_still=True)


BROWN = (0.16, 0.11, 0.07)
# leaf set, leaf length (of a 1-wide cell), twigs, leaves per twig, how far twigs hang, tint, saturation, value, leaf lies along u in the photo
SPRAYS = {
    "oak":    ("LeafSet016", 0.108, 37, 13, 0.10, (0.62, 0.78, 0.42), 0.95, 0.72, False),
    "maple":  ("LeafSet029", 0.120, 34, 12, 0.15, (0.95, 1.05, 0.75), 0.90, 0.95, True),
    "linden": ("LeafSet023", 0.102, 36, 13, 0.20, (0.72, 0.85, 0.55), 0.90, 0.78, True),
    "birch":  ("LeafSet014", 0.076, 38, 16, 0.75, (0.86, 0.95, 0.55), 1.05, 0.80, False),
    "apple":  ("LeafSet024", 0.112, 31, 11, 0.10, (1.0, 1.08, 0.85), 1.0, 1.05, False),
    "poplar": ("LeafSet023", 0.098, 34, 12, -0.25, (0.62, 0.80, 0.50), 0.9, 0.80, True),
    "shrub":  ("LeafSet022", 0.100, 37, 12, -0.10, (0.60, 0.78, 0.50), 0.95, 0.72, False),
    "rose":   ("LeafSet014", 0.092, 34, 12, 0.05, (0.55, 0.72, 0.42), 0.95, 0.68, False),
}


def spray(kind):
    """A tuft of leafy twigs as seen from outside the crown: twigs come out of the middle towards the viewer and
    all sides, leaves sit on their outer part, the rim is loose and one can look between the leaves."""
    leafset, size, twigs, per, droop, tint, sat, val, along_u = SPRAYS[kind]
    rnd = random.Random(kind + "tuft"); R = rnd.random
    s, cam = reset(); cam.location = (0, 0, 5); cam.data.ortho_scale = 1.0; s.cycles.samples = 48
    s.world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    sun(s, (-0.10, -0.85, -0.75), 2.2)   # light comes from above, as the tuft always stands upright in the game
    boxes = pieces(leafset)
    if leafset == "LeafSet029": boxes = [b for b in boxes if b[1] > 0.33 or b[0] < 0.33]
    if leafset == "LeafSet022": boxes = [b for b in boxes if b[0] > 0.3]
    c, wood, extra = Cards(), Cards(), Cards()
    for i in range(twigs):
        # Directions spread evenly over the half ball towards the viewer.
        z = 0.02 + 0.93 * ((i + 0.5) / twigs) ** 1.25; a = i * 2.39996 + 0.5 * R(); f = math.sqrt(max(0, 1 - z * z))
        d = Vector((math.cos(a) * f, math.sin(a) * f, z)).normalized()
        L = (0.36 + 0.10 * R()) * (1.0 if z < 0.5 else 0.8)
        start = Vector((0, 0, -0.22)); pts = []
        for j in range(6):
            t = j / 5; p = start + d * L * t + Vector((0, -droop * 0.30 * t * t, 0)) + Vector((R() - .5, R() - .5, 0)) * 0.012
            pts.append(p)
        wood.tube(pts, 0.0065, 0.0018, BROWN, 5)
        for j in range(per):
            q = 0.30 + 0.70 * (j + 0.6) / per; x = q * 5; k0 = min(4, int(x)); at = pts[k0].lerp(pts[k0 + 1], x - k0)
            along = (pts[k0 + 1] - pts[k0]).normalized(); lr = -1 if j % 2 else 1
            sidev = along.cross(Vector((0.2 * (R() - .5), 0.4, 1))).normalized() * lr
            out = (along * (0.35 + 0.75 * q) + sidev * (1.05 - 0.75 * q) + Vector((0, -0.22 - 0.25 * max(0, droop), 0.35 * (R() - 0.3)))).normalized()
            if j == per - 1: out = (along + Vector((0, -0.1, 0.1))).normalized()
            k = size * (0.66 + 0.5 * R()); b = boxes[int(R() * len(boxes))]
            asp = (1 / b[4]) if along_u else b[4]
            nrm = Vector((0.9 * (R() - .5) + d.x * 0.5, 0.75 + 0.5 * R(), 0.75 + 0.4 * d.z)).normalized()
            across = out.cross(nrm).normalized() * k * asp
            sh = 0.74 + 0.40 * R() + 0.10 * q; warm = 1 + 0.16 * (R() - .5)
            tipv = at + out * k
            if max(abs(tipv.x), abs(tipv.y)) > 0.485 or max(abs(at.x), abs(at.y)) > 0.47: continue
            c.leaf(b, at, out * k, across, 0.35 * R(), (sh * warm, sh, sh * (2 - warm)), along_u, False)
            if kind == "apple" and R() < 0.13 and max(abs(at.x), abs(at.y)) < 0.42: blossom(extra, at + Vector((0, 0, 0.05)), 0.030, rnd, (0.95, 0.80, 0.82), 5)
            if kind == "rose" and R() < 0.10 and max(abs(at.x), abs(at.y)) < 0.40: rose(extra, at + Vector((0, 0, 0.10)), 0.042, rnd)
    # Leaves at the heart, facing the viewer, so no bare fork shows.
    for i in range(round(38 * (0.13 / size) ** 1.2)):
        a = i * 2.4; r = 0.22 * math.sqrt(i / 38 / (0.13 / size) ** 1.2); at = Vector((math.cos(a) * r, math.sin(a) * r, 0.10 + 0.12 * R()))
        out = (Vector((math.cos(a + .6), math.sin(a + .6) - 0.35, 0.25 * (R() - .3)))).normalized(); k = size * (0.70 + 0.45 * R()); at = at - out * k * 0.5; b = boxes[int(R() * len(boxes))]
        asp = (1 / b[4]) if along_u else b[4]; nrm = Vector((0.8 * (R() - .5), 0.5 + 0.5 * R(), 1.0)).normalized(); sh = 0.80 + 0.40 * R(); warm = 1 + 0.16 * (R() - .5)
        c.leaf(b, at, out * k, out.cross(nrm).normalized() * k * asp, 0.3 * R(), (sh * warm, sh, sh * (2 - warm)), along_u, False)
    c.add(s, leaf_mat(leafset, tint, sat, val)); wood.add(s, flat_mat("wood")); extra.add(s, flat_mat("flowers"))
    shoot(s, f"{WORK}/{kind}.png")


def blossom(c, p, r, rnd, col, petals, up=None):
    up = up or Vector((rnd.random() - .5, rnd.random() * .6, 1)).normalized()
    a = up.orthogonal().normalized(); b = up.cross(a); off = rnd.random() * 6
    for i in range(petals):
        t = off + i / petals * math.tau; w = math.tau / petals * 0.55
        pts = [p]
        for k, rr in ((-1, .75), (-.45, 1), (.45, 1), (1, .75)):
            pts.append(p + (a * math.cos(t + w * k) + b * math.sin(t + w * k)) * r * rr + up * r * .22)
        s = 0.88 + 0.2 * rnd.random(); c.poly(pts, tuple(min(1, q * s) for q in col))
    disc = [p + up * r * .16 + (a * math.cos(i) + b * math.sin(i)) * r * .22 for i in np.linspace(0, math.tau, 7)[:-1]]
    c.poly(disc, (0.75, 0.52, 0.08))


def rose(c, p, r, rnd):
    up = Vector((rnd.random() - .5, rnd.random() * .5, 1.2)).normalized(); a = up.orthogonal().normalized(); b = up.cross(a)
    for ring, (rr, h, n) in enumerate(((1, 0, 6), (.72, .25, 5), (.42, .42, 4))):
        for i in range(n):
            t = i / n * math.tau + ring; w = math.pi / n * 1.25
            pts = [p + up * r * h * .6] + [p + (a * math.cos(t + w * k) + b * math.sin(t + w * k)) * r * rr * q + up * r * (h + .25) for k, q in ((-1, .85), (-.4, 1), (.4, 1), (1, .85))]
            s = (0.8 + .3 * rnd.random()) * (1 - .12 * ring); c.poly(pts, (min(1, .90 * s), .36 * s, .46 * s))


def spruce():
    rnd = random.Random(6); s, cam = reset(); cam.location = (0, 0.5, 5); cam.data.ortho_scale = 1.0; sun(s, (-.35, -.75, -1), 2.6)
    boxes = sorted(pieces("LeafSet019", 20000), key=lambda b: b[1]); c = Cards(); w = Cards()
    w.tube([Vector((0, 0, -.05)), Vector((0.01, .5, -.03)), Vector((0, .93, -.05))], .011, .003, BROWN)
    for i in range(26):
        t = i / 25; side = -1 if i % 2 else 1; ang = math.radians(66 - 48 * t + 10 * (rnd.random() - .5)) * side
        L = (0.50 * (1 - t) ** .75 + 0.17) * (.9 + .2 * rnd.random()); b = boxes[int(rnd.random() * len(boxes))]
        d = Vector((math.sin(ang), math.cos(ang), .12 * (rnd.random() - .5))) * L; p = Vector((0, .02 + .80 * t, -.03 + .03 * rnd.random()))
        if abs(d.x) > .48: d *= .48 / abs(d.x)
        if p.y + d.y > .99: d *= (.99 - p.y) / d.y
        sh = .8 + .35 * rnd.random()
        c.leaf(b, p, d, d.cross(Vector((0, 0, 1))).normalized() * d.length / b[4] * .92, .05, (sh, sh, sh), True, True)
    c.add(s, leaf_mat("LeafSet019", (1.12, 1.08, .62), .85, 1.35)); w.add(s, flat_mat("w")); shoot(s, f"{WORK}/spruce.png")


def blades(c, boxes, n, w, hmin, hmax, rnd, lean, col=(1, 1, 1), x0=0.0):
    for i in range(n):
        x = x0 + (rnd.random() - .5) * w; h = hmin + (hmax - hmin) * rnd.random() ** 1.3; b = boxes[int(rnd.random() * len(boxes))]
        d = Vector((x * lean * 1.6 + (rnd.random() - .5) * lean, 1, (rnd.random() - .5) * lean)).normalized() * h
        k = c.v; wid = max(.012, min(.030, h * b[4] * .8)); face = Vector((1, 0, .8 * (rnd.random() - .5))).normalized() * wid
        s = .75 + .45 * rnd.random(); y = .8 + .5 * rnd.random()
        tip = Vector((x, 0, 0)) + d
        if abs(tip.x) > .47: d.x *= .47 / abs(tip.x)
        c.leaf(b, Vector((x, 0, (rnd.random() - .5) * .3)), d, face, .25 * (rnd.random() - .3), (col[0] * s * (.8 + .35 * y), col[1] * s, col[2] * s))


def ground(kind):
    rnd = random.Random(kind); s, cam = reset(); R = rnd.random
    cam.location = (0, .5, 5); cam.data.ortho_scale = 1.0; sun(s, (-.4, -1.1, -.8), 2.6)
    long_ = [b for b in pieces("Foliage001", 9000)][:8]; thin = [b for b in pieces("Foliage006", 6000) if b[4] < .25]
    c, f, st, th = Cards(), Cards(), Cards(), Cards()
    if kind == "grass":
        blades(c, long_, 110, .84, .25, .78, rnd, .55, (1.25, 1.12, .9)); blades(th, thin, 170, .86, .22, .70, rnd, .6)
    elif kind == "tallgrass":
        blades(c, long_, 90, .74, .30, .75, rnd, .45, (1.3, 1.15, .85)); blades(th, thin, 90, .76, .28, .66, rnd, .5, (1.1, 1, .9))
        seed = Cards(); bx = [b for b in pieces("Foliage002", 9000)]
        for i in range(16):
            x = (R() - .5) * .6; b = bx[i % len(bx)]; h = .70 + .26 * R()
            seed.leaf(b, Vector((x, 0, .2)), Vector((x * .35, h, 0)), Vector((h * b[4] * 1.0, 0, 0)), .04, (1.15, 1.05, .8))
        seed.add(s, leaf_mat("Foliage002", (1, 1, 1), .9, 1.2))
    else:
        blades(c, long_, 70, .80, .18, .46, rnd, .55, (1.25, 1.12, .9)); blades(th, thin, 110, .82, .16, .44, rnd, .6)
        cols = {"white": (.93, .93, .90), "yellow": (.95, .72, .05), "purple": (.50, .24, .72), "red": (.85, .07, .04), "blue": (.20, .33, .85), "clover": (.86, .62, .74)}
        n = {"white": 16, "yellow": 18, "purple": 13, "red": 9, "blue": 13, "clover": 18}[kind]
        for i in range(n):
            x = (i + .5 + (R() - .5) * .8) / n * .84 - .42; h = .42 + .50 * R(); z = .25 * R()
            tip = Vector((x * 1.05, h, z)); st.tube([Vector((x * .8, 0, z)), Vector((x * .95, h * .5, z)), tip], .0045, .003, (.16, .30, .06), 4)
            up = Vector((.5 * (R() - .5), .75, .75)).normalized()
            if kind == "purple":
                for q in range(9):
                    blossom(f, tip - Vector((0, q * .022, 0)) + Vector((.024 * math.sin(q * 2.4), 0, .03 + .02 * math.cos(q * 2.4))), .016 + .0015 * q, rnd, cols[kind], 5, Vector((math.sin(q * 2.4), .3, 1)).normalized())
            elif kind == "clover":
                for q in range(9):
                    v = Vector((R() - .5, R() * .8, R())).normalized() * .024; blossom(f, tip + v, .013, rnd, cols[kind], 5, v.normalized())
            elif kind == "red": blossom(f, tip, .056, rnd, cols[kind], 4, up)
            elif kind == "blue": blossom(f, tip, .040, rnd, cols[kind], 9, up)
            elif kind == "yellow": blossom(f, tip, .034, rnd, cols[kind], 5, up)
            else: blossom(f, tip, .042, rnd, cols[kind], 13, up)
    th.add(s, leaf_mat("Foliage006", (1.0, .95, .8), .82, .95))
    c.add(s, leaf_mat("Foliage001", (1.05, 1.08, .8), .85, 1.6)); f.add(s, flat_mat("f")); st.add(s, flat_mat("st")); shoot(s, f"{WORK}/{kind}.png")


def lavender():
    rnd = random.Random(9); R = rnd.random; s, cam = reset(); cam.location = (0, .5, 5); cam.data.ortho_scale = 1.0; sun(s, (-.4, -1.1, -.8), 2.6)
    c, f, st = Cards(), Cards(), Cards(); long_ = pieces("Foliage001", 9000)[:8]
    blades(c, long_, 120, .55, .22, .50, rnd, .8, (.85, .95, .9))
    for i in range(34):
        x = (R() - .5) * .5; a = x * 1.5 + (R() - .5) * .2; h = .55 + .38 * R(); z = .3 * R(); tip = Vector((max(-.46, min(.46, x + a * h * .5)), h, z))
        st.tube([Vector((x * .6, 0, z)), tip], .004, .003, (.25, .36, .20), 4)
        for q in range(8):
            blossom(f, tip - Vector((0, q * .021, 0)) + Vector((.012 * math.sin(q * 2.4), 0, .02)), .013, rnd, (.45, .30, .72), 5, Vector((math.sin(q * 2.4), .2, 1)).normalized())
    c.add(s, leaf_mat("Foliage001", (1, 1, 1), .7, 1.4)); f.add(s, flat_mat("f")); st.add(s, flat_mat("st")); shoot(s, f"{WORK}/lavender.png")


def fern():
    rnd = random.Random(10); s, cam = reset(); cam.location = (0, .5, 5); cam.data.ortho_scale = 1.0; sun(s, (-.4, -1.1, -.8), 2.6)
    boxes = pieces("LeafSet019", 20000); c = Cards()
    for i in range(15):
        a = (i / 14 - .5) * 2.3 + .1 * (rnd.random() - .5); L = .82 * (.8 + .2 * rnd.random()); b = boxes[i % len(boxes)]
        d = Vector((math.sin(a), math.cos(a) * .95 + .1, 0)) * L
        if abs(d.x) > .47: d *= .47 / abs(d.x)
        sh = .8 + .4 * rnd.random(); c.leaf(b, Vector((0, .01, .1 * rnd.random())), d, d.cross(Vector((0, 0, 1))).normalized() * L / b[4] * .8, .1, (sh, sh, sh * .8), True, True)
    c.add(s, leaf_mat("LeafSet019", (1.25, 1.3, .6), .95, 1.9)); shoot(s, f"{WORK}/fern.png")


BARKS = {"bark_oak": ("pine_bark", 1.05, .55, (1.02, 1, .95)), "bark_birch": (None, 1, 1, (1, 1, 1)), "bark_pine": ("tree_bark_03", 1.0, .8, (1.05, .98, .9)), "bark_smooth": ("japanese_sycamore", 1.1, .7, (1, 1, .96))}


def rock():
    """The picture of the mossy rocks' own shapes: the used top two thirds of their photo sheet."""
    d = os.path.join(TEX, "../models/rock_moss_set_01/textures/rock_moss_set_01_diff_1k.jpg")
    im = Image.open(d).convert("RGB"); im = im.crop((0, 0, im.width, im.height * 2 // 3)).resize((512, 512), Image.LANCZOS)
    a = np.asarray(im).astype(float) / 255; g = a.mean(2, keepdims=True); a = g + (a - g) * .6
    a = np.clip(a * np.array([118, 114, 98]) / 255 / a.mean((0, 1)), 0, 1)
    Image.fromarray((np.dstack([a, np.ones((512, 512))]) * 255).astype(np.uint8), "RGBA").save(f"{WORK}/rock.png")


def bark(kind):
    src, val, sat, tint = BARKS[kind]
    if src is None:  # white birch: a smooth photographed bark lifted to white, with the dark dashes birches have
        a = np.asarray(Image.open(f"{TEX}/japanese_sycamore/albedo.jpg").convert("RGB").resize((512, 512), Image.LANCZOS)).astype(float) / 255
        g = a.mean(2, keepdims=True); a = .80 + (g - g.mean()) * .75 + (a - g) * .25
        rnd = random.Random(5); m = np.zeros((512, 512))
        yy, xx = np.mgrid[0:512, 0:512]
        for _ in range(95):
            cx, cy, w, h = rnd.random() * 512, rnd.random() * 512, 6 + rnd.random() ** 3 * 70, 1.2 + rnd.random() * 3.5
            dx = (xx - cx + 256) % 512 - 256; dy = (yy - cy + 256) % 512 - 256 + 2 * np.sin(xx / 17)
            m = np.maximum(m, np.clip(1.6 - (dx / w) ** 2 - (dy / h) ** 2, 0, 1) * (.5 + .5 * rnd.random()))
        a = a * (1 - m[..., None]) + np.array([.17, .15, .14]) * m[..., None]
    else:
        a = np.asarray(Image.open(f"{TEX}/{src}/albedo.jpg").convert("RGB").resize((512, 512), Image.LANCZOS)).astype(float) / 255
        ao = f"{TEX}/{src}/ao.jpg"
        if os.path.exists(ao): a *= .45 + .55 * np.asarray(Image.open(ao).convert("L").resize((512, 512))).astype(float)[..., None] / 255
        g = a.mean(2, keepdims=True); a = g + (a - g) * sat
        a *= .36 / a.mean() * val
    a = np.clip(a * np.array(tint), 0, 1)
    im = np.dstack([a, np.ones((512, 512))]); Image.fromarray((im * 255).astype(np.uint8), "RGBA").save(f"{WORK}/{kind}.png")


# The average colour of each leafy cell as seen in daylight: natural, varied greens rather than the scans' neon.
MEAN = {"oak": (62, 102, 38), "maple": (84, 124, 48), "linden": (72, 116, 46), "birch": (106, 142, 54), "apple": (76, 120, 58), "poplar": (60, 110, 46),
        "spruce": (44, 82, 46), "shrub": (58, 100, 42), "fern": (74, 130, 46), "rose": (50, 96, 44), "grass": (96, 134, 56), "tallgrass": (132, 138, 66)}


def grade(im, kind):
    if kind not in MEAN: return im
    a = np.asarray(im).astype(float); rgb = a[..., :3]; w = a[..., 3] > 120
    green = w & (rgb[..., 1] >= rgb[..., 2] * 1.05) & (rgb[..., 1] > rgb[..., 0] * .8)   # not blossoms or twigs
    m = rgb[green].mean(0); t = np.array(MEAN[kind], float)
    g = rgb[..., 1:2]; soft = t * (g / m[1]); own = rgb * (t / m)
    out = np.where(green[..., None], (soft * .45 + own * .55), rgb); return Image.fromarray(np.dstack([out, a[..., 3]]).clip(0, 255).astype(np.uint8), "RGBA")


def bleed(im):
    """Spread leaf colour into the cut-out parts so smaller copies get no dark or white rims."""
    a = np.asarray(im).astype(float); al = a[..., 3:] / 255; rgb = a[..., :3] * (al > .4); w = (al > .4).astype(float)
    out, have = rgb.copy(), w.copy()
    for r in (2, 4, 8, 16, 32, 64, 128):
        def blur(x): return uniform_filter(x.astype(np.float32), (2 * r + 1, 2 * r + 1, 1), mode="nearest")
        b, bw = blur(rgb), blur(w); fill = np.where(bw > 1e-3, b / np.maximum(bw, 1e-3), 0)
        need = (have < .5) & (bw > 1e-3); out = np.where(need, fill, out); have = np.where(need, 1, have)
    mean = rgb.sum((0, 1)) / max(1, w.sum()); out = np.where(have < .5, mean, out)
    alpha = np.clip((al[..., 0] - .12) / .7, 0, 1) * 255
    return Image.fromarray(np.dstack([out, alpha]).clip(0, 255).astype(np.uint8), "RGBA")


def main():
    os.makedirs(WORK, exist_ok=True); os.makedirs(OUT, exist_ok=True)
    for k in TREE_CELLS + GROUND_CELLS:
        if ONLY and k not in ONLY: continue
        if k in SPRAYS: spray(k)
        elif k == "spruce": spruce()
        elif k == "lavender": lavender()
        elif k == "fern": fern()
        elif k == "rock": rock()
        elif k.startswith("bark"): bark(k)
        else: ground(k)
    if not all(os.path.exists(f"{WORK}/{k}.png") for k in TREE_CELLS + GROUND_CELLS): return
    for cells, rows, name in ((TREE_CELLS, 4, "leaves"), (GROUND_CELLS, 2, "groundcover")):
        W = Image.new("RGBA", (2048, 512 * rows))
        for i, k in enumerate(cells): W.paste(bleed(grade(Image.open(f"{WORK}/{k}.png").convert("RGBA"), k)), (i % 4 * 512, i // 4 * 512))
        W.save(f"{OUT}/{name}.png", optimize=True)


main()
