"""What shows when a car loses its bonnet or bumper: the ready-made engine of the workshop's hoist (vinish.dev, CC BY 4.0), a radiator, the crash
beam and the dark tub round them. Writes bay.bytes beside the cars; CarModel.cs fits it into each kind."""
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "../../art"))
from kit import V, Model
from machines import machine

# bare: below 0 metal of that brightness (the shader knows). The engine is grey castings, greasy: any brighter and it shone blue.
e = machine("engine-hoist", "Engine|.*Pulley", about="Engine", lod=2)
lo, hi = e.size()
print("engine", e.tris, lo.round(2), hi.round(2))
k = .62 / (hi[1] - lo[1])
parts = []


def take(m, group, bare):
    v, n = np.array(m.v), np.array(m.n)
    parts.append((v, n, np.array([bare(c) for c in m.co]), np.full(len(v), group), np.array(m.t).reshape(-1, 3)))


# its pulleys face the front of the car (+z)
mid = (lo + hi) / 2
turned = Model("e"); turned.add(e, (0, 0, 0), 0.0)
pul = machine("engine-hoist", ".*Pulley", about="Engine", lod=2)
side = np.array(pul.v).mean(0) - mid
yaw = np.degrees(np.arctan2(-side[0], side[2])) if abs(side[0]) > abs(side[2]) else (0. if side[2] > 0 else 180.)
yaw = round(yaw / 90) * 90.
print("pulleys at", side.round(2), "turn", yaw)
fit = Model("fit"); s = Model("s"); s.add(e, -mid * k, 0, k); fit.add(s, (0, .60, 1.40), -yaw)
take(fit, 0, lambda c: -float(np.clip(np.mean(c[1:4]) * .6, .06, .34)))
f = Model("front")
f.box(V(0, .50, 2.20), (1.26, .10, .07), "metal", (.7, .7, .72))
for x in (-.42, .42):
    f.box(V(x, .47, 1.98), (.09, .10, .42), "metal", (.5, .5, .52))
f.box(V(0, .52, 1.955), (.80, .40, .03), "metal", (.05, .05, .05), skip="Z")
# The radiator's face: a black tank at each side, and between them flat pipes with dark fins, edge to edge, so that they bend as one sheet.
# Hardly lighter than their gaps: strong stripes looked like a zebra once they were folded.
xs = [-.43, -.36, -.12, .12, .36, .43]
ys = [.29 + .46 * i / 26 for i in range(27)]
for i, (x, q) in enumerate(zip(xs, xs[1:])):
    if i in (0, 4):
        for y, w in zip(ys[::13], ys[13::13]):
            f.poly([V(x, y, 2.055), V(q, y, 2.055), V(q, w, 2.055), V(x, w, 2.055)], V(0, 0, 1), "metal", (.035, .035, .036))
        continue
    for k_, (y, w) in enumerate(zip(ys, ys[1:])):
        c = .10 if k_ % 2 else .055
        f.poly([V(x, y, 2.055), V(q, y, 2.055), V(q, w, 2.055), V(x, w, 2.055)], V(0, 0, 1), "metal", (c, c, c * 1.04))
f.box(V(0, .77, 2.03), (.92, .05, .08), "metal", (.12, .12, .12))
take(f, 1, lambda c: -float(np.mean(c[1:4])))
t = Model("tub")
P = lambda x, y, z: V(x, y, z)
for a, b, n in (((-.60, .30, .92), (-.60, .30, 2.10), (1, 0, 0)), ((.60, .30, .92), (.60, .30, 2.10), (-1, 0, 0))):
    a, b = np.array(a, float), np.array(b, float); up = V(0, .42, 0)
    t.poly([a, b, b + up, a + up], np.array(n, float), "metal"); t.poly([a, b, b + up, a + up], -np.array(n, float), "metal")
t.poly([P(-.60, .30, .92), P(.60, .30, .92), P(.60, .82, .92), P(-.60, .82, .92)], V(0, 0, 1), "metal")
t.poly([P(-.60, .30, .92), P(.60, .30, .92), P(.60, .30, 2.10), P(-.60, .30, 2.10)], V(0, 1, 0), "metal")
take(t, 0, lambda c: -.015)    # black of its own: what one car keeps in its dark corner is another one's paint (the Lumen's bay was red)
v, n, b, g = (np.concatenate([p[i] for p in parts]) for i in range(4))
o, T = 0, []
for p in parts:
    T.append(p[4] + o); o += len(p[0])
T = np.concatenate(T)
with open(os.path.join(HERE, "../../../Assets/_Friendvale/Art/Cars/Resources/Cars/bay.bytes"), "wb") as fh:
    fh.write(struct.pack("<ii", len(v), T.size))
    fh.write(np.concatenate([v, n, b[:, None], g[:, None]], 1).astype("<f4").tobytes())
    fh.write(T.astype("<u2").tobytes())
print(len(v), len(T), v.min(0).round(2), v.max(0).round(2))
