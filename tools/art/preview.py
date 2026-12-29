"""Draws models with Blender's Cycles on this computer, to judge shape and texture before a Unity run.
Not used by the game. preview.scene(list of (Model, position, yaw, paint), camera...)."""
import math
import os

import bpy
import numpy as np

from kit import LAYERS

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = ROOT + "/Assets/_Friendvale/Art"
LAYER_DIR = ART + "/Building"


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def world(sky="Noon", strength=1.0):
    w = bpy.data.worlds.new("w")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"] if "Background" in nt.nodes else nt.nodes.new("ShaderNodeBackground")
    env = nt.nodes.new("ShaderNodeTexEnvironment")
    env.image = bpy.data.images.load(f"{ART}/Sky/{sky}/sky.hdr")
    nt.links.new(env.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength


def sun(angles=(50, -35), power=3.2, color=(1, .95, .87)):
    l = bpy.data.lights.new("sun", "SUN")
    l.energy, l.angle, l.color = power, math.radians(0.6), color
    o = bpy.data.objects.new("sun", l)
    bpy.context.collection.objects.link(o)
    # angles are the game's: height and turn
    h, y = math.radians(angles[0]), math.radians(angles[1])
    d = np.array([math.sin(y) * math.cos(h), -math.sin(h), math.cos(y) * math.cos(h)])
    from mathutils import Vector
    o.rotation_euler = Vector((d[0], d[2], d[1])).to_track_quat("-Z", "Y").to_euler()


def split(i, kind):
    """One layer cut out of the sheet, kept in /tmp (bumps get their blue channel back)."""
    from PIL import Image
    src = f"{LAYER_DIR}/buildings_{kind}.jpg"
    out = f"/tmp/layers/{i:02d}_{kind}.png"
    if not os.path.exists(out) or os.path.getmtime(out) < os.path.getmtime(src):
        os.makedirs("/tmp/layers", exist_ok=True)
        im = Image.open(src)
        s = im.width // 4
        im = im.crop((i % 4 * s, i // 4 * s, i % 4 * s + s, i // 4 * s + s))
        if kind == "surface":
            r, g, _ = im.split()
            im = Image.merge("RGB", (r, g, Image.new("L", im.size, 245)))
        im.save(out)
    return out


_mats = {}


def layer_material(i, paint):
    key = (i, paint)
    if key in _mats:
        return _mats[key]
    m = bpy.data.materials.new(LAYERS[i])
    m.use_nodes = True
    nt = m.node_tree
    N = nt.nodes
    b = N["Principled BSDF"]
    tex = N.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(split(i, "albedo"), check_existing=True)
    col = N.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    sep = N.new("ShaderNodeSeparateColor")
    nt.links.new(col.outputs[0], sep.inputs[0])
    last = tex.outputs[0]
    acc = N.new("ShaderNodeAttribute")
    acc.attribute_name = "Acc"
    for sock, c in ((sep.outputs[1], paint[0]), (sep.outputs[2], paint[1]), (acc.outputs["Fac"], paint[2])):
        mix = N.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        nt.links.new(sock, mix.inputs[0])
        nt.links.new(last, mix.inputs[6])
        mix.inputs[7].default_value = tuple(c) + (1,)
        last = mix.outputs[2]
    ao = N.new("ShaderNodeMix")
    ao.data_type, ao.blend_type = "RGBA", "MULTIPLY"
    ao.inputs[0].default_value = 0.6
    nt.links.new(last, ao.inputs[6])
    comb = N.new("ShaderNodeCombineColor")
    for k in range(3):
        nt.links.new(sep.outputs[0], comb.inputs[k])
    nt.links.new(comb.outputs[0], ao.inputs[7])
    nt.links.new(ao.outputs[2], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.08 if LAYERS[i] == "glass" else 0.75
    nrm = split(i, "surface")
    if True:
        nt_ = N.new("ShaderNodeTexImage")
        nt_.image = bpy.data.images.load(nrm, check_existing=True)
        nt_.image.colorspace_settings.name = "Non-Color"
        nm = N.new("ShaderNodeNormalMap")
        nt.links.new(nt_.outputs[0], nm.inputs[1])
        nt.links.new(nm.outputs[0], b.inputs["Normal"])
    _mats[key] = m
    return m


_meshes = {}


def add_model(model, at=(0, 0, 0), yaw=0.0, paint=((1, 1, 1), (1, 1, 1), (1, 1, 1)), scale=1.0):
    key = (id(model), paint)
    if key not in _meshes:
        me = bpy.data.meshes.new(model.name)
        v = np.array(model.v)[:, [0, 2, 1]]
        t = np.array(model.t).reshape(-1, 3)[:, ::-1]
        me.from_pydata(v.tolist(), [], t.tolist())
        idx = t.reshape(-1)
        uv = me.uv_layers.new(name="UV")
        uv.data.foreach_set("uv", np.array(model.uv)[idx].astype("f4").ravel())
        c = np.array(model.co)
        a = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
        rgba = np.ones((len(idx), 4), "f4")
        rgba[:, 0], rgba[:, 1], rgba[:, 2] = c[idx, 0], c[idx, 1], c[idx, 2]
        a.data.foreach_set("color", rgba.ravel())
        f = me.attributes.new("Acc", "FLOAT", "CORNER")
        f.data.foreach_set("value", c[idx, 3].astype("f4"))
        used = sorted(set(model.la))
        for i in used:
            me.materials.append(layer_material(i, paint))
        la = np.array(model.la)[t[:, 0]]
        me.polygons.foreach_set("material_index", [used.index(x) for x in la])
        me.normals_split_custom_set_from_vertices(np.array(model.n)[:, [0, 2, 1]].tolist())
        me.update()
        _meshes[key] = me
    o = bpy.data.objects.new(model.name, _meshes[key])
    o.location = (at[0], at[2], at[1])
    o.rotation_euler = (0, 0, -math.radians(yaw))
    o.scale = (scale,) * 3
    bpy.context.collection.objects.link(o)
    return o


def ground(size=200, image=None, tile=4.0):
    bpy.ops.mesh.primitive_plane_add(size=size)
    o = bpy.context.object
    m = bpy.data.materials.new("ground")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.95
    if image:
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(image)
        c = m.node_tree.nodes.new("ShaderNodeTexCoord")
        mp = m.node_tree.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (size / tile,) * 3
        m.node_tree.links.new(c.outputs["UV"], mp.inputs[0])
        m.node_tree.links.new(mp.outputs[0], t.inputs[0])
        m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    else:
        b.inputs["Base Color"].default_value = (0.12, 0.2, 0.05, 1)
    o.data.materials.append(m)


def shoot(path, eye, target, w=960, h=540, samples=24, fov=50):
    from mathutils import Vector
    s = bpy.context.scene
    c = bpy.data.cameras.new("c")
    c.angle = math.radians(fov)
    o = bpy.data.objects.new("c", c)
    bpy.context.collection.objects.link(o)
    e, t = Vector((eye[0], eye[2], eye[1])), Vector((target[0], target[2], target[1]))
    o.location = e
    o.rotation_euler = (t - e).to_track_quat("-Z", "Y").to_euler()
    s.camera = o
    s.render.engine = "CYCLES"
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 3
    s.render.resolution_x, s.render.resolution_y = w, h
    s.view_settings.view_transform = "AgX"
    s.view_settings.look = "AgX - Medium High Contrast"
    s.render.filepath = path
    s.render.image_settings.file_format = "JPEG" if path.endswith("jpg") else "PNG"
    bpy.ops.render.render(write_still=True)
