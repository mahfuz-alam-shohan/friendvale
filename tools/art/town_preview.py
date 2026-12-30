"""Pictures of the whole town from tools/preview's output, drawn by Blender (no Unity needed).
python3 tools/art/town_preview.py /tmp/town.bin <view> <out.jpg>"""
import math
import os
import struct
import sys

import bpy
import numpy as np

import preview as P
from kit import LAYERS

LEAVES = os.path.join(os.path.dirname(__file__), "../../Assets/_Friendvale/Art/Nature/leaves.png")
VIEWS = dict(
    far=((1060, 12, 1000), (1000, 2, 1104), 24), far2=((990, 6, 1010), (905, 2, 1090), 24),
    gap=((1062, 13, 815), (1050, 2, 838), 50),
    fly1=((975, 9.5, 858), (1034, 3.2, 893), 72), fly2=((1000, 8.2, 884), (1040, 6.8, 885), 70),
    above=((1130, 120, 770), (1010, 0, 1000), 58), flyover=((985, 1.7, 838), (1040, 5, 890), 68), under=((1027, 1.7, 846), (1022, 4, 905), 65),
    deck=((960, 8.0, 885), (1060, 5.5, 960), 62), street=((1000, 1.7, 1080), (930, 2.2, 1092), 62), square=((1027, 1.8, 968), (1020, 4, 1040), 64),
    shops=((965, 1.8, 975), (948, 2.5, 1030), 64), junction=((1010, 9, 950), (1040, 0, 985), 60), homes=((890, 1.7, 1155), (1000, 2, 1166), 60),
    low=((900, 45, 830), (1010, 0, 930), 55),
    petrol=((905, 2.0, 884), (886, 2.2, 862), 66), wash=((1142, 2.4, 886), (1161, 2, 858), 62), garage=((1168.5, 1.9, 903), (1190, 2.4, 917), 68),
    yards=((870, 38, 905), (890, 0, 860), 50), yards2=((1165, 42, 902), (1172, 0, 885), 62))


def read(path):
    with open(path, "rb") as f:
        d = f.read()
    o = 0

    def i4():
        nonlocal o
        o += 4
        return struct.unpack_from("<i", d, o - 4)[0]

    def arr(t, n, w):
        nonlocal o
        a = np.frombuffer(d, t, n * w, o).reshape(n, w)
        o += a.nbytes
        return a

    def name():
        nonlocal o
        n = d[o]
        s = d[o + 1:o + 1 + n].decode()
        o += 1 + n
        return s
    out = []
    for _ in range(i4()):
        nm = name()
        at = arr("<f4", 1, 3)[0]
        nv, nt = i4(), i4()
        out.append((nm, at, arr("<f4", nv, 3), arr("<f4", nv, 3), arr("<f4", nv, 4), arr("u1", nv, 4), arr("<i4", nt // 3, 3)))
    plants = []
    for _ in range(i4()):
        k = name()
        plants.append((k,) + tuple(arr("<f4", 1, 5)[0]))
    return out, plants


def material(i):
    m = bpy.data.materials.new(LAYERS[i])
    m.use_nodes = True
    nt, N = m.node_tree, m.node_tree.nodes
    b = N["Principled BSDF"]
    t = N.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(P.split(i, "albedo"), check_existing=True)
    c = N.new("ShaderNodeVertexColor")
    c.layer_name = "Col"
    x = N.new("ShaderNodeMix")
    x.data_type, x.blend_type = "RGBA", "MULTIPLY"
    x.inputs[0].default_value = 1
    nt.links.new(t.outputs[0], x.inputs[6])
    nt.links.new(c.outputs[0], x.inputs[7])
    nt.links.new(x.outputs[2], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.1 if LAYERS[i] == "glass" else 0.8
    if LAYERS[i] not in ("glass", "signs", "paint", "signs2"):
        n = N.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(P.split(i, "surface"), check_existing=True)
        n.image.colorspace_settings.name = "Non-Color"
        q = N.new("ShaderNodeNormalMap")
        nt.links.new(n.outputs[0], q.inputs[1])
        nt.links.new(q.outputs[0], b.inputs["Normal"])
    return m


def main(path, views, out):
    parts, plants = read(path)
    P.reset()
    P.world()
    P.sun((48, -35), 3.4)
    mats = [material(i) for i in range(len(LAYERS))]
    V, N, U, C, T = [], [], [], [], []
    k = 0
    for nm, at, v, n, u, c, t in parts:
        if not len(v):
            continue
        V.append(v + at), N.append(n), U.append(u), C.append(c), T.append(t + k)
        k += len(v)
    v, n, u, c, t = (np.concatenate(a) for a in (V, N, U, C, T))
    v, n, t = v[:, [0, 2, 1]], n[:, [0, 2, 1]], t[:, ::-1]
    me = bpy.data.meshes.new("town")
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.ravel())
    me.loops.add(t.size)
    me.loops.foreach_set("vertex_index", t.ravel())
    me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, t.size, 3))
    me.polygons.foreach_set("loop_total", np.full(len(t), 3))
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", u[t[:, 0], 2].astype("i4"))
    idx = t.ravel()
    uv = me.uv_layers.new(name="UV")
    uv.data.foreach_set("uv", u[idx, :2].astype("f4").ravel())
    a = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    f = c[idx].astype("f4") / 255
    rgb = f[:, :3] ** 2 * (0.45 + 0.55 * f[:, 3:4])
    a.data.foreach_set("color", np.hstack([rgb, np.ones((len(rgb), 1))]).astype("f4").ravel())
    me.update()
    me.validate()
    o = bpy.data.objects.new("town", me)
    bpy.context.collection.objects.link(o)
    g = bpy.ops.mesh.primitive_plane_add(size=900, location=(1024, 1024, -0.001))
    go = bpy.context.object
    lm = material(LAYERS.index("lawn"))
    lm.node_tree.nodes.remove([x for x in lm.node_tree.nodes if x.type == "MIX"][0])
    tx = [x for x in lm.node_tree.nodes if x.type == "TEX_IMAGE"]
    mp, co = lm.node_tree.nodes.new("ShaderNodeMapping"), lm.node_tree.nodes.new("ShaderNodeTexCoord")
    mp.inputs["Scale"].default_value = (225, 225, 225)
    lm.node_tree.links.new(co.outputs["UV"], mp.inputs[0])
    for x in tx:
        lm.node_tree.links.new(mp.outputs[0], x.inputs[0])
    lm.node_tree.links.new(tx[0].outputs[0], lm.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    go.data.materials.append(lm)
    # the real trees and plants
    import nature
    leaf = nature.leaf_material(os.path.abspath(LEAVES), "game")
    lib = {m.name: nature.to_mesh(m, leaf) for m in nature.grow_all() if "#" not in m.name}
    for i, (kind, x, y, z, yaw, size) in enumerate(plants):
        if kind == "flowers":
            nm = ("lavender", "rosebush", "fern")[i % 3]
        elif kind == "shrub":
            nm = ("shrub0", "shrub1", "rosebush")[i % 3]
        else:
            nm = f"{kind}{i % nature.SHAPES[kind]}"
        ob = bpy.data.objects.new(kind, lib[nm])
        ob.location, ob.rotation_euler, ob.scale = (x, z, y), (0, 0, -math.radians(yaw)), (size,) * 3
        bpy.context.collection.objects.link(ob)
    for w in views.split(","):
        eye, to, fov = VIEWS[w]
        P.shoot(f"{out}/{w}.jpg", eye, to, 1280, 720, 10, fov)


main(sys.argv[1], sys.argv[2], sys.argv[3])
