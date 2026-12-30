"""Which corners of a finished car nobody sees from outside while it is whole. What crashes do is in Code/Runtime/Cars/CarDents.cs."""
import numpy as np


def buried(m, rays=40):
    """Which corners nobody sees from outside while the car is whole: the dark layers right behind the skin."""
    import bpy  # brings mathutils with it
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    V, N = m["V"], m["N"]
    T = m["solid"][m["C"][m["solid"][:, 0], 0] < 23.5]
    tree = BVHTree.FromPolygons([Vector(p) for p in V.tolist()], T.tolist())
    i = np.arange(rays)
    y = 1.0 - (i + .5) / rays * 1.25                       # from above down to a little below level
    a = i * 2.39996
    r = np.sqrt(1 - y * y)
    D = np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
    out = np.ones(len(V), "u1")
    seen = {}
    for k, (p, n) in enumerate(zip(V, N)):
        key = (*np.round(p, 3), *np.round(n, 1))
        if key not in seen:
            o = Vector(p + n * .006)
            seen[key] = not any(tree.ray_cast(o, Vector(d), 6.0)[0] is None for d in D[D @ n > .08])
        out[k] = seen[key]
    return out
