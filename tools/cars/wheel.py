"""Wheels: tyre, rim with spokes, brake. Made round the y axis, outside towards +y, centre at 0."""
import numpy as np

import solid as so


def tyre(R, rim, w, seg, rows):
    h = w / 2
    full = [(rim, h * .80), (rim + (R - rim) * .20, h * .95), (rim + (R - rim) * .60, h), (R - .012, h * .90), (R, h * .70), (R, h * .35),
            (R, -h * .35), (R, -h * .70), (R - .012, -h * .90), (rim + (R - rim) * .6, -h), (rim, -h * .85)]
    pick = {3: [0, 2, 3, 4, 7, 9, 10], 2: [0, 3, 8, 10], 1: [0, 4, 7]}[rows]
    return so.lathe([full[i] for i in pick], seg, angle=50 if rows == 3 else 75)


def rim(R, w, spec, seg):
    """R: outer edge of the rim. Returns {swatch: piece}."""
    n, twin, wide, deep = spec["spokes"], spec.get("twin", 0.), spec["wide"], spec.get("deep", .02)
    h = w / 2
    lip = so.lathe([(R + .004, h * .80), (R + .001, h * .86), (R - .012, h * .84), (R - .020, h * .62), (R - .024, -h * .7)], seg, angle=35)
    face, sides = [], []
    hub_r, y_hub, y_rim = spec.get("hub", .062), h * .62, h * .74
    rs = [hub_r * .75, (hub_r + R) * .48, R - .018]
    ys = [y_hub, y_hub - deep, y_rim]
    for i in range(n):
        for s in ((-1, 1) if twin else (0,)):
            a = 2 * np.pi * i / n + np.pi / 2
            P, Q = [], []
            for k, (r, y) in enumerate(zip(rs, ys)):
                half = wide[k] / 2
                off = s * twin * (.35 + .65 * (k / 2)) * R if twin else 0.
                lean = spec.get("lean", 0.) * (k / 2) ** 1.5
                for e in (-1, 1):
                    ang = a + lean
                    c, d = np.array([np.cos(ang), 0, np.sin(ang)]), np.array([-np.sin(ang), 0, np.cos(ang)])
                    P.append(c * r + d * (off + e * half) + np.array([0, y, 0]))
                    Q.append(c * r + d * (off + e * half * 1.35) + np.array([0, y - spec.get("thick", .035), 0]))
            P, Q = np.array(P), np.array(Q)
            T = [(0, 1, 3), (0, 3, 2), (2, 3, 5), (2, 5, 4)]
            face.append(so.piece(P, np.array([t[::-1] for t in T]) if np.cross(P[1] - P[0], P[3] - P[0])[1] < 0 else np.array(T), 50))
            V = np.concatenate([P, Q])
            S = []
            for e in (0, 1):
                for k in (0, 1):
                    a0, a1, b0, b1 = 2 * k + e, 2 * k + 2 + e, 6 + 2 * k + e, 6 + 2 * k + 2 + e
                    S += [(a0, a1, b1), (a0, b1, b0)] if e else [(a1, a0, b0), (a1, b0, b1)]
            S = np.array(S)
            m = V[S].mean(1) - V.mean(0)
            f = np.cross(V[S[:, 1]] - V[S[:, 0]], V[S[:, 2]] - V[S[:, 0]])
            flip = (f * m).sum(1) < 0
            S[flip] = S[flip][:, ::-1]
            sides.append(so.piece(V, S, 30))
    hub = so.lathe([(.0005, y_hub + .006), (hub_r * .55, y_hub + .006), (hub_r * .62, y_hub + .001), (hub_r * 1.05, y_hub), (hub_r * 1.15, y_hub - .03)], 12 if seg > 20 else 8, angle=35)
    return {"rim_face": so.join(*face), "rim_dark": so.join(*sides), "rim_metal": so.join(lip, hub)}


def brake(R, seg):
    disc = so.lathe([(R * .30, .022), (R * .32, .012), (R * .72, .012), (R * .72, -.012)], seg, angle=35)
    V, T, N, uv = so.sweep([(-.075, 0), (-.05, .055), (.05, .055), (.075, 0), (.05, -.012), (-.05, -.012)], [-.03, .045], angle=40)
    cal = so.move((V, T, N, uv), (0, 0, R * .66))
    cal = so.move(cal, (0, 0, 0), so.turn("y", -62))
    return {"disc": disc, "caliper": cal}
