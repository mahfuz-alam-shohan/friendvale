"""Adds icons to the finished sheet (Art/Screens/Resources/Screens/sheet.png + sheet.json) without drawing all of it anew: a shelf at its foot, the same
100-unit field, heavy round lines and distance to the edge as icons.js and sheet.js make. Run again after sheet.js:  python3 tools/menu/more_icons.py"""
import json
import math
import os

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "../../Assets/_Friendvale/Art/Screens/Resources/Screens/")
UP, SPREAD, PAD, S = 12, 6, 7, 100


class Pencil:
    def __init__(s):
        s.n = (S + 2 * PAD) * UP
        s.im = Image.new("L", (s.n, s.n), 0)
        s.d = ImageDraw.Draw(s.im)

    def p(s, x, y):
        return ((x + 50 + PAD) * UP, (y + 50 + PAD) * UP)

    def dot(s, x, y, r, c=255):
        (a, b), k = s.p(x, y), r * UP
        s.d.ellipse([a - k, b - k, a + k, b + k], fill=c)

    def line(s, w, *q, c=255):
        pts = [s.p(q[i], q[i + 1]) for i in range(0, len(q), 2)]
        s.d.line(pts, fill=c, width=int(w * UP), joint="curve")
        for i in range(0, len(q), 2):
            s.dot(q[i], q[i + 1], w / 2, c)

    def poly(s, *q, c=255, w=0):
        s.d.polygon([s.p(q[i], q[i + 1]) for i in range(0, len(q), 2)], fill=c)
        if w:
            s.line(w, *q, *q[:2], c=c)

    def box(s, x, y, w, h, r, c=255):
        s.d.rounded_rectangle([*s.p(x, y), *s.p(x + w, y + h)], r * UP, fill=c)

    def arc(s, x, y, r, w, a, b, c=255):
        q = []
        for i in range(41):
            t = math.radians(a + (b - a) * i / 40)
            q += [x + math.cos(t) * r, y + math.sin(t) * r]
        s.line(w, *q, c=c)

    def drop(s, x, y, r, c=255):
        """A drop with its tip up; r: of its round part."""
        q = []
        for i in range(49):
            t = math.radians(-30 + 240 * i / 48)
            q += [x + math.cos(t) * r, y + math.sin(t) * r]
        s.poly(x, y - r * 2.15, *q, c=c)


def wrench(p):
    p.line(15, -21, 21, 13, -13)
    p.dot(-23, 23, 12); p.dot(-24, 24, 4.6, 0)
    p.dot(19, -19, 20)
    p.poly(14, -28, 28, -14, 46, -32, 32, -46, c=0); p.dot(21, -21, 9.9, 0)


def pump(p):
    p.box(-32, -38, 42, 72, 7); p.box(-24, -29, 26, 20, 3, 0)
    p.box(-38, 32, 54, 8, 3)
    p.line(6.5, 10, 2, 20, 2, 22, 5, 22, 22); p.arc(29.5, 22, 7.5, 6.5, 180, 0); p.line(6.5, 37, 22, 37, -12, 23, -28)
    p.poly(29, -16, 40, -12, 40, 0, 31, 0)


def bolt(p):
    p.poly(8, -42, -24, 8, -3, 8, -8, 42, 25, -10, 4, -10, w=5)


def wash(p):
    # a car under falling water
    p.poly(-24, 8, -17, -7, 17, -7, 24, 8, w=5); p.poly(-15, 5, -11, -2, 11, -2, 15, 5, c=0)
    p.box(-36, 6, 72, 23, 8); p.dot(-22, 17, 5, 0); p.dot(22, 17, 5, 0)
    p.box(-32, 24, 13, 14, 4); p.box(19, 24, 13, 14, 4)
    for x, y in ((-26, -24), (0, -20), (26, -24)):
        p.drop(x, y, 6.2)


def hose(p):
    # a hand lance with its spray
    p.line(9, -38, 33, -9, 4); p.line(12, -38, 34, -27, 23); p.line(8, -27, 26, -20, 38)
    for a in (-66, -45, -24):
        t = math.radians(a)
        for r in (18, 34, 50):
            p.dot(-6 + math.cos(t) * r, 1 + math.sin(t) * r, 3.6 + r * .02)


def tow(p):
    # a hook on its cable
    p.line(7, 0, -46, 0, -26); p.dot(0, -19, 11); p.dot(0, -19, 4.4, 0)
    p.line(10, 0, -9, 0, 4); p.arc(-3, 19, 16, 10, -78, 190)
    p.poly(-27, 6, -8, 12, -22, 24)


def can(p):
    p.poly(-26, -16, 12, -16, 26, -2, 26, 36, -26, 36, w=8)
    p.line(7, -20, -18, -20, -31, 4, -31, 4, -18); p.line(8, 18, -14, 32, -30)
    p.line(6.5, -13, 1, 13, 25, c=0); p.line(6.5, 13, 1, -13, 25, c=0)


def stop(p):
    p.box(-24, -24, 48, 48, 9)


def seat(p):
    # a car seat from the side: head rest, back, cushion
    p.line(15, -25, -36, -22, -29)
    p.line(20, -21, -11, -12, 20); p.line(20, -10, 23, 26, 19)
    p.line(7, -12, 41, 28, 41)


def fist(p):
    # a fist from the front: four fingers over a thumb, and the wrist
    p.box(-15, 14, 33, 26, 7)
    p.box(-34, -30, 68, 54, 15)
    for x in (-17, 0, 17):
        p.line(4.4, x, -34, x, -3, c=0)
    p.line(4.4, -40, -3, 40, -3, c=0)
    p.box(-37, -7, 52, 24, 12, 0); p.box(-33, -3, 44, 17, 8.5)


ICONS = [wrench, pump, bolt, wash, hose, tow, can, stop, seat, fist]

if __name__ == "__main__":
    j = json.load(open(OUT + "sheet.json"))
    a = np.asarray(Image.open(OUT + "sheet.png")).copy()
    names = [f.__name__ for f in ICONS]
    if any(i["name"] in names for i in j["icons"]):          # made before: take the old shelf off
        first = min(i["y"] for i in j["icons"] if i["name"] in names)
        a = a[:first]
        j["icons"] = [i for i in j["icons"] if i["name"] not in names]
    side = S + 2 * PAD
    h = (side + 3) // 4 * 4
    shelf = np.zeros((h, a.shape[1]), "u1")
    for k, f in enumerate(ICONS):
        p = Pencil(); f(p)
        on = np.asarray(p.im) > 127
        d = distance_transform_edt(on) - distance_transform_edt(~on)
        d = d.reshape(side, UP, side, UP).mean((1, 3)) / UP
        shelf[:side, k * side:(k + 1) * side] = np.clip(np.round(255 * (.5 + d / (2 * SPREAD))), 0, 255)
        j["icons"].append(dict(name=f.__name__, x=k * side, y=a.shape[0], w=side, h=side, iw=S, ih=S))
    a = np.vstack([a, shelf])
    j["h"] = int(a.shape[0])
    Image.fromarray(a).save(OUT + "sheet.png", optimize=True)
    open(OUT + "sheet.json", "w").write(json.dumps(j, separators=(",", ":"), ensure_ascii=False))
    print(a.shape, names)
