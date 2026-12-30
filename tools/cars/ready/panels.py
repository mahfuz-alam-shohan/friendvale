"""Which sheet of metal every corner of a finished car belongs to, taken from the ready-made car itself, where each is a piece of its own:
so sheets can bend apart at their seams, stand open or be lost in a crash. Also which corners lie hidden behind the skin."""
import re
import sys
import os

import numpy as np

sys.path.append(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../art"))

NONE, FRONT, REAR, HOOD, BOOT, ROOF, WING_L, WING_R, DOOR_L, DOOR_R, BACKDOOR_L, BACKDOOR_R, SIDE_L, SIDE_R, MIRROR_L, MIRROR_R = range(16)
NAMES = "none front rear hood boot roof wing_l wing_r door_l door_r backdoor_l backdoor_r side_l side_r mirror_l mirror_r".split()


def source(path):
    """The painted sheets of the ready-made car in the game's places: a list of (triangles, which)."""
    import machines as M
    M.HERE, name = os.path.split(path)
    name = name[:-4]
    M._files.pop(name, None)
    g, _ = M._open(name)
    mats = [a["name"] for a in g["materials"]]
    z, p, q, m = M.parts(name, 0)["Body"]
    p = p * [-1, 1, -1]
    p = p[np.array([mats[i].startswith("Paint") for i in m])]
    group = M._loose(p)
    lo, hi = p.reshape(-1, 3).min(0), p.reshape(-1, 3).max(0)
    out = []
    for u in np.unique(group):
        t = p[group == u]
        a, b = t.reshape(-1, 3).min(0), t.reshape(-1, 3).max(0)
        c, s = (a + b) / 2, b - a
        side = 0 if c[0] < 0 else 1
        front = c[2] > 0
        if (s < .3).all() and abs(c[0]) > .85 and s[0] > .15: k = MIRROR_L + side
        elif len(t) < 450 and s.max() < .4: k = -1                        # small things go with the sheet beside them
        elif s[0] > 1.5 and s[1] > .9 and c[2] < 0: k = BOOT
        elif s[0] > 1.5 and s[2] < 1.3: k = FRONT if front else REAR
        elif s[0] > .95 and a[1] > 1.0 and s[2] > .8: k = ROOF
        elif s[0] > .9: k = HOOD if front else BOOT
        elif front and c[2] > .75: k = WING_L + side
        elif s[1] < .15 and s[2] > 1.5: k = SIDE_L + side
        elif s[2] > 2.4 or c[2] < -.85: k = SIDE_L + side
        elif c[2] > -.05: k = DOOR_L + side
        else: k = BACKDOOR_L + side
        if s[0] > 1.5 and s[2] > 1.3: k = HOOD if c[2] > .7 else ROOF                             # a coupe's roof and sides are one sheet
        out.append((t, k))
    return out


def find(m, sheets, reach=.30):
    """For every corner of a finished mesh the sheet it goes with (0: none; wheels, seats and the like)."""
    import bpy  # brings mathutils with it
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    T = np.concatenate([t for t, k in sheets if k > 0])
    K = np.concatenate([np.full(len(t), k) for t, k in sheets if k > 0])
    V = T.reshape(-1, 3)
    tree = BVHTree.FromPolygons([Vector(p) for p in V.tolist()], np.arange(len(V)).reshape(-1, 3).tolist())
    out = np.zeros(len(m["V"]), "u1")
    part = m["C"][:, 0]
    for i, p in enumerate(m["V"].tolist()):
        if part[i] in (1, 2, 3, 4, 5, 24):
            continue
        co, _, t, d = tree.find_nearest(Vector(p), reach)
        if co is not None and d < (reach if abs(p[2]) > 1.0 or part[i] >= 6 else .05):
            out[i] = K[t]
    # a front door is its own part already
    out[(part == 6) | (part == 22)] = DOOR_L
    out[(part == 7) | (part == 23)] = DOOR_R
    out[part == 16] = NONE
    return out


if __name__ == "__main__":
    for n in sys.argv[1:]:
        print(n)
        for t, k in source(n):
            if len(t) > 60:
                v = t.reshape(-1, 3)
                print("  ", NAMES[k] if k >= 0 else "-", len(t), v.min(0).round(2), v.max(0).round(2))
