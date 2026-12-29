"""The inside of a car: seats, dashboard, steering wheel, doors' inner side, floor. Everything from the driver's seat point."""
import numpy as np

import solid as so


def seat(w=.52, back=.62, lean=20, lite=False):
    """Seat point at 0: where a driver's hips are; x forward, z up. Returns {swatch: piece}."""
    ys = np.array([-1, -.72, -.40, .40, .72, 1.]) * w / 2
    def bolster(x, y, z, up, k):
        t = abs(y) / (w / 2)
        return (k * (1 if t > .5 else 0) - (.035 if t > .95 else 0))
    cu = [(-.20, -.145), (.27, -.10), (.335, -.055), (.325, -.005), (.25, .015), (.0, -.045), (-.20, -.055)]
    cushion = so.sweep(cu, ys, lambda x, y, z: (x, y, z + (bolster(x, y, z, 0, .035) if z > -.06 else 0) * (1 if x > -.1 else .3)), 60)
    b = back
    ba = [(-.05, -.08), (.045, -.02), (.055, .14), (.030, .30), (.035, b - .10), (.01, b), (-.055, b + .005), (-.095, b - .12), (-.115, .10), (-.10, -.08)]
    bk = so.sweep(ba, ys, lambda x, y, z: (x + (bolster(x, y, z, 0, .042) if x > 0 else 0) * (1 if .05 < z < b * .8 else .35), y * (1 - .16 * max(0, (z - .30) / b)), z), 60)
    head = so.move(so.pillow((.10, .27, .175), .045, 1), (-.045, 0, b + .115))
    post = so.move(so.pillow((.022, .13, .10), .008, 1), (-.045, 0, b + .01))
    T = so.turn("y", -lean)
    at = np.array([-.20, 0, -.03])
    up = so.move(so.join(bk, head), at, T)
    return {"leather": so.join(cushion, up), "metal_dark": so.move(post, at, T)}


def steering(R=.185, seg=22):
    """The wheel's axis is +x here (towards the driver is -x); turned and placed by the car."""
    a = np.linspace(0, 2 * np.pi, seg, endpoint=False)
    path = [(0, R * np.cos(t), R * np.sin(t) * (.96 if np.sin(t) > 0 else .90)) for t in a]
    ring = so.tube(path, .0155, 6, close=True)
    boss = so.move(so.pillow((.05, .15, .125), .03, 1), (.012, 0, -.008))
    arms = [so.move(so.pillow((.018, .13, .036), .008, 1), (.008, s * .11, .0)) for s in (-1, 1)] + [so.move(so.pillow((.018, .045, .10), .008, 1), (.008, 0, -.11))]
    return {"leather_dark": ring, "plastic": boss, "metal_dark": so.join(*arms)}


def quad(a, b, c, d):
    V = np.array([a, b, c, d], float)
    n = np.cross(V[1] - V[0], V[3] - V[0])
    n /= np.linalg.norm(n)
    return V, np.array([(0, 1, 2), (0, 2, 3)]), np.tile(n, (4, 1)), np.array([(0, 0), (1, 0), (1, 1), (0, 1)], float)
