"""Makes the building texture array: 24 surfaces of 1024 px in one 4 x 6 sheet Unity cuts into layers.
buildings_albedo.jpg: colour with the small shadows (ambient occlusion) already in it.
buildings_surface.jpg: red and green are the bumps (normal x, y), blue is how shiny it is.
Source photos: CC0 from Poly Haven and ambientCG, fetched on the art-lab branch (see docs/art-credits.md).

Usage: python3 pack_layers.py <folder with the fetched textures> <output folder>
       python3 pack_layers.py <folder> <output folder> concrete signs2 ...     (only these layers, the others stay as they are)
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from kit import LAYERS

S = 1024
# layer: (source, how light on average (None keeps the photo), colour kept 0..1, shine, bump strength)
SOURCES = dict(
    plaster=("white_stucco", 0.80, 0.25, 0.10, 0.8), brick=("red_brick", None, 0.8, 0.12, 1.0),
    siding=("WoodSiding009", 0.78, 0.15, 0.25, 1.0), claytile=("RoofingTiles014A", 0.50, 0.85, 0.2, 1.0),
    slate=("grey_roof_tiles_02", 0.58, 0.4, 0.3, 1.0), shingle=("roof_slates_02", 0.62, 0.3, 0.15, 1.0),
    stone=("plaster_stone_wall_02", None, 0.75, 0.1, 1.0), wood=("hinoki_planks", None, 0.8, 0.25, 1.0),
    paving=("PavingStones126A", 0.62, 0.28, 0.15, 1.0), asphalt=("asphalt_04", 0.36, 0.04, 0.12, 0.8),
    cobble=("cobblestone_floor_08", None, 0.7, 0.2, 1.0), metal=("box_profile_metal_sheet", 0.45, 0.0, 0.5, 1.0),
    palebrick=("red_brick", 0.72, 0.12, 0.15, 0.9),
    lawn=("Grass005", 0.40, 0.62, 0.06, 0.7), planks=("brown_planks_03", 0.55, 0.5, 0.15, 1.0),
    soil=("winter_leaves", 0.27, 0.6, 0.05, 1.0),
    wornbrick=("painted_worn_brick", 0.74, 0.35, 0.18, 1.0))

# The average colour a photo is brought to, where the scan's own hue is off.
TINT = {"Grass005": (75, 111, 34),
        # Pale things carry some warmth: in full sun a neutral light grey comes out as plain white.
        "white_stucco": (204, 199, 188), "WoodSiding009": (200, 195, 184), "PavingStones126A": (152, 142, 126), "asphalt_04": (75, 76, 78)}


def lin(a):
    return np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)


def srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)


def load(path, mode="RGB"):
    return np.asarray(Image.open(path).convert(mode).resize((S, S), Image.LANCZOS), float) / 255


def photo(src, d, mean, keep, shine, bump):
    a = lin(load(f"{src}/{d}/albedo.jpg"))
    lum = a @ np.array([0.2126, 0.7152, 0.0722])
    a = lum[..., None] * (1 - keep) + a * keep
    ao = load(f"{src}/{d}/ao.jpg", "L") if os.path.exists(f"{src}/{d}/ao.jpg") else np.ones((S, S))
    a *= (0.35 + 0.65 * ao)[..., None]
    if mean:
        a *= lin(np.array(mean)) / (a @ np.array([0.2126, 0.7152, 0.0722])).mean()
    if d in TINT:
        t = lin(np.array(TINT[d]) / 255)
        a = t * (a / a.mean((0, 1)))
    n = load(f"{src}/{d}/normal.jpg")
    n = 0.5 + (n - 0.5) * bump
    rough = load(f"{src}/{d}/rough.jpg", "L") if os.path.exists(f"{src}/{d}/rough.jpg") else np.full((S, S), 0.8)
    gl = np.clip(shine * (1.0 + (rough.mean() - rough) * 1.5), 0, 1)
    return srgb(a), np.dstack([n[..., 0], n[..., 1], gl])


def noise(size, seed):
    r = np.random.default_rng(seed)
    out = np.zeros((S, S))
    for k, w in ((size, 0.6), (size * 4, 0.3), (size * 16, 0.1)):
        g = np.tile(r.random((k, k)), (3, 3))
        im = Image.fromarray((g * 255).astype("u1")).resize((S * 3, S * 3), Image.BICUBIC).crop((S, S, 2 * S, 2 * S))
        out += w * np.asarray(im, float) / 255
    return out


def paint():
    n = noise(8, 3)
    a = np.repeat((0.81 + 0.05 * (n - 0.5))[..., None], 3, 2) * np.array([1.0, 0.965, 0.885])
    return a, np.dstack([np.full((S, S), 0.5), np.full((S, S), 0.5), 0.35 + 0.1 * (n - 0.5)])


def glass():
    """Four rooms seen through a window, two by two: curtains, a blind, plants, a lamp and shelves."""
    im = Image.new("RGB", (S, S))
    h = S // 2
    for q in range(4):
        r = np.random.default_rng(40 + q)
        yy, xx = np.mgrid[0:h, 0:h] / h
        base = np.array([[0.20, 0.21, 0.23], [0.23, 0.215, 0.20], [0.19, 0.22, 0.21], [0.24, 0.22, 0.20]][q])
        room = base * (0.75 + 0.5 * np.exp(-((xx - 0.55) ** 2 + (yy - 0.45) ** 2) * 5))[..., None]
        p = Image.fromarray((np.clip(room, 0, 1) * 255).astype("u1"))
        d = ImageDraw.Draw(p)
        if q in (1, 3):
            for i in range(3):
                y = int(h * (0.42 + i * 0.16))
                d.rectangle((h * 0.3, y, h * 0.75, y + 5), fill=(74, 58, 44))
                x = h * 0.32
                while x < h * 0.72:
                    w = r.integers(6, 16)
                    c = tuple(int(v) for v in r.integers(45, 110, 3))
                    d.rectangle((x, y - r.integers(24, 48), x + w, y), fill=c)
                    x += w + r.integers(1, 7)
        if q == 3:
            d.ellipse((h * 0.38, h * 0.2, h * 0.6, h * 0.34), fill=(196, 176, 134))
        if q in (0, 2):
            d.rectangle((h * 0.36, h * 0.3, h * 0.62, h * 0.52), fill=(92, 88, 80))
            d.rectangle((h * 0.38, h * 0.32, h * 0.6, h * 0.5), fill=(112, 124, 128))
        p = p.filter(ImageFilter.GaussianBlur(5))
        a = np.asarray(p, float) / 255
        # curtains hang in folds on both sides (a blind over the top for one room)
        cw = [0.24, 0.12, 0.2, 0.26][q]
        edge = np.minimum(xx, 1 - xx) + 0.015 * np.sin(yy * 9)
        folds = 0.72 + 0.16 * np.sin(xx * 95) + 0.08 * np.sin(xx * 211 + yy * 3)
        cur = np.array([[0.84, 0.82, 0.77], [0.75, 0.72, 0.66], [0.80, 0.83, 0.80], [0.86, 0.80, 0.70]][q]) * folds[..., None]
        m = np.clip((cw - edge) * 60, 0, 1)[..., None]
        a = a * (1 - m) + cur * m
        if q == 1:
            slat = (0.66 + 0.16 * np.sin(yy * 150))[..., None] * np.array([0.92, 0.9, 0.85])
            m = np.clip((0.36 - yy) * 80, 0, 1)[..., None]
            a = a * (1 - m) + slat * m
        a *= (0.72 + 0.28 * np.clip(yy * 6, 0, 1))[..., None]  # the frame's shadow on top
        p = Image.fromarray((np.clip(a, 0, 1) * 255).astype("u1"))
        if q == 2:  # a plant on the sill
            d = ImageDraw.Draw(p)
            for i in range(60):
                x, y = h * 0.5 + r.normal() * 40, h * 0.86 - abs(r.normal()) * 46
                g = int(r.integers(70, 130))
                d.ellipse((x - 9, y - 5, x + 9, y + 5), fill=(g // 2, g, g // 2 - 10))
            d.rectangle((h * 0.44, h * 0.87, h * 0.56, h), fill=(150, 88, 60))
        # uv (0, 0) is the bottom left of the sheet, so room 0 sits there
        im.paste(p, ((q % 2) * h, (1 - q // 2) * h))
    return np.asarray(im, float) / 255, np.dstack([np.full((S, S), 0.5), np.full((S, S), 0.5), np.full((S, S), 0.95)])


def hedge(src):
    """Dense small leaves, drawn from photographed leaves, tiling in every direction."""
    leaf = Image.open(f"{src}/LeafSet014/albedo.jpg").convert("RGB")
    al = Image.open(f"{src}/LeafSet014/alpha.jpg").convert("L")
    w, hh = leaf.size
    cuts = [(x * w // 3, y * hh // 2, (x + 1) * w // 3, (y + 1) * hh // 2) for x in range(3) for y in range(2)]
    r = np.random.default_rng(9)
    out = Image.new("RGB", (S, S), (14, 22, 9))
    for depth in range(4):
        for i in range(1500):
            c = cuts[r.integers(0, 6)]
            s = int(r.integers(30, 54))
            a = float(r.random() * 360)
            l = leaf.crop(c).resize((s, s), Image.LANCZOS)
            m = al.crop(c).resize((s, s), Image.LANCZOS)
            f = (0.2 + 0.22 * depth) * (0.75 + 0.5 * r.random())
            l = l.point(lambda v: int(min(255, v * f)))
            l, m = l.rotate(a, expand=True), m.rotate(a, expand=True)
            x, y = int(r.integers(0, S)), int(r.integers(0, S))
            for dx in (0, -S):
                for dy in (0, -S):
                    out.paste(l, (x + dx, y + dy), m)
    a = lin(np.asarray(out, float) / 255)
    l = a @ np.array([0.2126, 0.7152, 0.0722])
    a = l[..., None] * 0.12 + a * 0.88
    a = srgb(a * lin(np.array(0.31)) / l.mean() * np.array([0.80, 1.05, 0.62]))
    lum = np.asarray(out.convert("L").filter(ImageFilter.GaussianBlur(2)), float) / 255
    gx, gy = np.roll(lum, 1, 1) - np.roll(lum, -1, 1), np.roll(lum, -1, 0) - np.roll(lum, 1, 0)
    return a, np.dstack([np.clip(0.5 + gx * 1.6, 0, 1), np.clip(0.5 + gy * 1.6, 0, 1), np.full((S, S), 0.2)])


def font(px, bold=True):
    base = os.path.dirname(os.path.abspath(__file__)) + "/fonts/"
    return ImageFont.truetype(base + ("CrimsonPro-SemiBold.ttf" if bold else "Inter-SemiBold.otf"), px)


# Signs in the "signs" layer: name -> (column, row from the top, columns, rows) on an 8 x 16 grid.
SIGNS = {}


def signs():
    """Shop boards, street names and road signs, lettered here."""
    im = Image.new("RGB", (S, S), (232, 230, 224))
    d = ImageDraw.Draw(im)
    u, v = S // 8, S // 16

    def board(name, text, c, r, w, h, back, ink, serif=True, frame=True):
        SIGNS[name] = (c, r, w, h)
        x0, y0, x1, y1 = c * u, r * v, (c + w) * u, (r + h) * v
        d.rectangle((x0, y0, x1, y1), fill=back)
        if frame:
            d.rectangle((x0 + 7, y0 + 7, x1 - 8, y1 - 8), outline=ink, width=3)
        px = int((y1 - y0) * (0.62 if serif else 0.56))
        while d.textlength(text, font=font(px, serif)) > (x1 - x0) - 44:
            px -= 1
        d.text(((x0 + x1) / 2, (y0 + y1) / 2), text, font=font(px, serif), fill=ink, anchor="mm")

    cream, gold = (243, 236, 216), (222, 184, 104)
    shops = [("bakery", "Morning Loaf Bakery", (112, 52, 40), cream), ("cafe", "The Copper Kettle", (34, 62, 54), gold),
             ("market", "Friendvale Market", (36, 78, 48), cream), ("florist", "Blossom & Fern", (228, 206, 200), (96, 44, 58)),
             ("books", "Turning Pages Books", (30, 46, 78), cream), ("post", "Post Office", (134, 32, 34), cream),
             ("clinic", "Village Clinic", (236, 240, 240), (30, 92, 104)), ("toys", "The Toy Box", (216, 160, 52), (60, 34, 24)),
             ("barber", "Corner Barber", (44, 44, 48), cream), ("tools", "Hill & Son Hardware", (88, 62, 40), cream),
             ("hall", "Town Hall", (226, 220, 206), (54, 46, 40)), ("library", "Public Library", (222, 216, 202), (48, 58, 76)),
             ("school", "Friendvale School", (40, 66, 92), cream), ("bus", "Bus stop", (28, 72, 124), (255, 255, 255))]
    for i, (n, t, b, k) in enumerate(shops):
        board(n, t, i % 2 * 4, i // 2, 4, 1, b, k)
    streets = ["Station Road", "Main Street", "Maple Street", "Orchard Lane", "Garden Street", "Hillside Lane", "Willow Lane", "Mill Lane"]
    for i, t in enumerate(streets):
        board("street%d" % (i + 1), t, i % 4 * 2, 8 + i // 4, 2, 1, (24, 74, 56), (255, 255, 255), serif=False, frame=False)
    for i, t in enumerate(["Park Row", "Bell Street", "Meadow Lane"]):
        board("street%d" % (i + 9), t, i * 2, 7, 2, 1, (24, 74, 56), (255, 255, 255), serif=False, frame=False)
    board("welcome", "Welcome to Friendvale", 0, 10, 8, 2, (38, 70, 52), cream)

    def cell(name, c):
        SIGNS[name] = (c * 2, 12, 2, 4)
        return c * 2 * u, 12 * v, 2 * u
    x, y, w = cell("stop", 0)
    d.rectangle((x, y, x + w, y + w), fill=(178, 24, 28))
    d.text((x + w / 2, y + w / 2), "STOP", font=font(92, False), fill=(255, 255, 255), anchor="mm")
    x, y, w = cell("limit", 1)
    d.rectangle((x, y, x + w, y + w), fill=(186, 26, 30))
    d.ellipse((x + 30, y + 30, x + w - 30, y + w - 30), fill=(250, 250, 248))
    d.text((x + w / 2, y + w / 2), "30", font=font(128, False), fill=(20, 20, 22), anchor="mm")
    x, y, w = cell("crossing", 2)
    d.rectangle((x, y, x + w, y + w), fill=(24, 84, 156))
    d.polygon([(x + w / 2, y + 34), (x + w - 34, y + w - 48), (x + 34, y + w - 48)], fill=(250, 250, 250))
    d.ellipse((x + 116, y + 80, x + 140, y + 104), fill=(20, 20, 22))
    d.line([(x + 128, y + 104), (x + 124, y + 150), (x + 100, y + 192)], fill=(20, 20, 22), width=11)
    d.line([(x + 124, y + 150), (x + 154, y + 192)], fill=(20, 20, 22), width=11)
    d.line([(x + 102, y + 142), (x + 127, y + 118), (x + 156, y + 136)], fill=(20, 20, 22), width=9)
    x, y, w = cell("clock", 3)
    d.rectangle((x, y, x + w, y + w), fill=(60, 50, 40))
    d.ellipse((x + 8, y + 8, x + w - 8, y + w - 8), fill=(246, 242, 230))
    for k in range(12):
        a = k * np.pi / 6
        d.line([(x + w / 2 + np.sin(a) * 92, y + w / 2 - np.cos(a) * 92), (x + w / 2 + np.sin(a) * 108, y + w / 2 - np.cos(a) * 108)], fill=(30, 28, 26), width=8 if k % 3 == 0 else 4)
    d.line([(x + w / 2, y + w / 2), (x + w / 2 + 40, y + w / 2 - 46)], fill=(30, 28, 26), width=9)
    d.line([(x + w / 2, y + w / 2), (x + w / 2 - 34, y + w / 2 - 82)], fill=(30, 28, 26), width=6)
    return np.asarray(im, float) / 255 * 0.95, np.dstack([np.full((S, S), 0.5), np.full((S, S), 0.5), np.full((S, S), 0.35)])


def concrete(src):
    """A smooth workshop floor and forecourt: cast slabs of 4 m with a sawn joint, worn grey, a few dark spots."""
    a, n = photo(src, "clean_asphalt", 0.56, 0.0, 0.30, 0.9)
    big, small = noise(3, 21), noise(12, 22)
    a = a * (0.90 + 0.20 * big)[..., None] * np.array([1.0, 0.985, 0.955])
    a *= (1 - 0.16 * np.clip((small - 0.60) * 6, 0, 1))[..., None]
    n[..., 2] = np.clip(0.30 + 0.25 * (big - 0.5) + 0.3 * np.clip((small - 0.62) * 6, 0, 1), 0, 1)
    k = np.arange(S)
    d = np.minimum(k, S - 1 - k) / S * 4.0                       # metres from the slab's edge
    cut = np.clip(1.3 - d / 0.012, 0, 1)
    line = np.maximum(cut[None, :], cut[:, None])
    return a * (1 - 0.55 * line)[..., None], n


def tiles():
    """White wall tiles, 15 cm, with a grey joint and a soft edge."""
    k = 8
    x = (np.arange(S) + 0.5) / S * k
    e = np.minimum(x % 1, 1 - x % 1) * 0.15 / 1.0                # metres from the joint's middle (tile 0.15 m)
    joint = np.clip(1.5 - e / 0.0020, 0, 1)
    j = np.maximum(joint[None, :], joint[:, None])
    r = np.random.default_rng(4)
    each = np.kron(r.random((k, k)), np.ones((S // k, S // k)))
    a = np.array([0.89, 0.885, 0.86]) * (0.965 + 0.05 * each)[..., None]
    a = a * (1 - j)[..., None] + np.array([0.60, 0.585, 0.55]) * j[..., None]
    slope = np.clip(1 - e / 0.0085, 0, 1) ** 2 * 0.30
    s = np.where(x % 1 < 0.5, -1, 1) * slope
    nx = np.repeat(s[None, :], S, 0) * (1 - joint[:, None])
    ny = np.repeat(-s[:, None], S, 1) * (1 - joint[None, :])
    tilt = np.kron(r.normal(0, 0.012, (k, k)), np.ones((S // k, S // k)))
    return a, np.dstack([0.5 + 0.5 * nx + tilt, 0.5 + 0.5 * ny - tilt, 0.72 * (1 - j) + 0.1 * j])


SIGNS2 = {}          # on an 8 x 16 grid too: the garage, the wash and the petrol station


def signs2():
    """Their signs, and the goods on the shop's shelves (rows of packets, bottles and tins without any brand)."""
    k = 2                                                      # drawn at twice the size, then made smaller
    im = Image.new("RGB", (S * k, S * k), (226, 222, 212))
    d = ImageDraw.Draw(im)
    u, v = S * k // 8, S * k // 16
    cream, ink, navy, red, teal = (244, 238, 222), (32, 34, 38), (28, 46, 74), (158, 34, 30), (22, 86, 98)

    def at(name, c, r, w, h):
        SIGNS2[name] = (c, r, w, h)
        return c * u, r * v, (c + w) * u, (r + h) * v

    def text(x, y, t, px, fill, serif=False, room=None, anchor="mm"):
        while room and d.textlength(t, font=font(px, serif)) > room:
            px -= 1
        d.text((x, y), t, font=font(px, serif), fill=fill, anchor=anchor)

    def board(name, t, c, r, w, h, back, pen, serif=True, size=0.62):
        x0, y0, x1, y1 = at(name, c, r, w, h)
        d.rectangle((x0, y0, x1, y1), fill=back)
        d.rectangle((x0 + 12, y0 + 12, x1 - 13, y1 - 13), outline=pen, width=5)
        text((x0 + x1) / 2, (y0 + y1) / 2, t, int((y1 - y0) * size), pen, serif, x1 - x0 - 80)
    board("garage", "Friendvale Garage", 0, 0, 4, 1, navy, cream)
    board("wash", "Car Wash", 4, 0, 4, 1, teal, (250, 250, 246))
    board("petrol", "Station Road Petrol", 0, 1, 4, 1, red, cream)
    board("station_shop", "Shop", 4, 1, 2, 1, red, cream)
    board("enter", "Enter", 6, 1, 1, 1, (30, 96, 62), (250, 250, 246), False, 0.4)
    board("exit", "Exit", 7, 1, 1, 1, (120, 36, 32), (250, 250, 246), False, 0.4)

    # the tall price board: names of the fuels, no numbers of money yet
    x0, y0, x1, y1 = at("prices", 0, 2, 2, 5)
    d.rectangle((x0, y0, x1, y1), fill=(30, 32, 36))
    d.rectangle((x0, y0, x1, y0 + v * 1.4), fill=red)
    text((x0 + x1) / 2, y0 + v * 0.72, "Petrol", 118, cream, True, x1 - x0 - 60)
    for i, (n, c) in enumerate((("Petrol", (74, 170, 92)), ("Diesel", (222, 170, 60)), ("Electric", (86, 156, 214)))):
        y = y0 + v * (1.75 + i * 1.05)
        d.rounded_rectangle((x0 + 26, y, x1 - 26, y + v * 0.86), 14, fill=(46, 49, 54))
        d.rectangle((x0 + 26, y + 14, x0 + 42, y + v * 0.86 - 14), fill=c)
        text(x0 + 70, y + v * 0.43, n, 58, (236, 236, 232), anchor="lm")
        d.ellipse((x1 - 84, y + v * 0.43 - 15, x1 - 54, y + v * 0.43 + 15), fill=c)

    x0, y0, x1, y1 = at("open", 2, 2, 2, 1)
    d.rectangle((x0, y0, x1, y1), fill=(20, 22, 26))
    d.rounded_rectangle((x0 + 24, y0 + 20, x1 - 24, y1 - 20), 30, outline=(232, 92, 62), width=8)
    text((x0 + x1) / 2, (y0 + y1) / 2, "OPEN", 74, (255, 206, 150))
    x0, y0, x1, y1 = at("height", 3, 3, 1, 1)
    d.rectangle((x0, y0, x1, y1), fill=(244, 196, 48))
    text((x0 + x1) / 2, (y0 + y1) / 2, "3.0 m", 90, ink, False, u - 40)
    x0, y0, x1, y1 = at("stripes", 3, 4, 1, 1)
    d.rectangle((x0, y0, x1, y1), fill=(236, 186, 40))
    for i in range(-1, 5):
        a = x0 + i * u / 4
        d.polygon([(a, y1), (a + u / 8, y1), (a + u / 8 + v, y0), (a + v, y0)], fill=(28, 28, 30))
    x0, y0, x1, y1 = at("no_smoking", 2, 3, 1, 2)
    d.rectangle((x0, y0, x1, y1), fill=(248, 248, 244))
    cx, cy, q = (x0 + x1) / 2, y0 + u * 0.40, u * 0.33
    d.rectangle((cx - q * 0.62, cy - 8, cx + q * 0.35, cy + 12), fill=ink)
    d.rectangle((cx + q * 0.40, cy - 8, cx + q * 0.6, cy + 12), fill=(210, 90, 40))
    d.ellipse((cx - q, cy - q, cx + q, cy + q), outline=(196, 28, 32), width=22)
    d.line((cx - q * 0.7, cy - q * 0.7, cx + q * 0.7, cy + q * 0.7), fill=(196, 28, 32), width=22)
    text(cx, y1 - 34, "No smoking", 44, ink, False, u - 24)
    x0, y0, x1, y1 = at("tools_board", 2, 5, 2, 2)                                     # a board with the outlines of tools
    d.rectangle((x0, y0, x1, y1), fill=(122, 92, 62))
    for gx in range(int(x0) + 16, int(x1), 24):
        for gy in range(int(y0) + 16, int(y1), 24):
            d.ellipse((gx - 3, gy - 3, gx + 3, gy + 3), fill=(74, 54, 36))
    r = np.random.default_rng(12)
    for i in range(9):
        a = x0 + 40 + i * (x1 - x0 - 80) / 8
        L = 150 - i * 11
        d.line((a, y0 + 40, a, y0 + 40 + L), fill=(178, 182, 186), width=13)
        for yy in (y0 + 40, y0 + 40 + L):
            d.ellipse((a - 16, yy - 16, a + 16, yy + 16), fill=(188, 192, 196)); d.ellipse((a - 7, yy - 7, a + 7, yy + 7), fill=(92, 70, 48))
    for i in range(7):
        a = x0 + 60 + i * 62
        d.line((a, y1 - 40, a, y1 - 96), fill=(184, 188, 192), width=8)
        d.rounded_rectangle((a - 10, y1 - 150, a + 10, y1 - 92), 8, fill=[(186, 40, 34), (226, 160, 40), (34, 92, 150)][i % 3])

    x0, y0, x1, y1 = at("map", 4, 2, 2, 3)                                             # a poster of hills and a road
    d.rectangle((x0, y0, x1, y1), fill=(238, 220, 178))
    d.ellipse((x0 + 300, y0 + 60, x0 + 400, y0 + 160), fill=(240, 132, 62))
    d.polygon([(x0, y0 + 260), (x0 + 170, y0 + 130), (x0 + 330, y0 + 250), (x1, y0 + 170), (x1, y1), (x0, y1)], fill=(92, 132, 108))
    d.polygon([(x0, y0 + 330), (x0 + 260, y0 + 230), (x1, y0 + 330), (x1, y1), (x0, y1)], fill=(58, 98, 78))
    d.polygon([(x0 + 200, y1), (x0 + 330, y1), (x0 + 268, y0 + 250), (x0 + 258, y0 + 250)], fill=(206, 200, 186))
    d.rectangle((x0, y1 - 74, x1, y1), fill=(32, 52, 60))
    text((x0 + x1) / 2, y1 - 38, "Drive slowly, see more", 44, cream, True, x1 - x0 - 40)
    d.rectangle((x0, y0, x1 - 1, y1 - 1), outline=(60, 44, 34), width=10)
    x0, y0, x1, y1 = at("screen", 6, 2, 2, 2)                                          # a till's or a machine's screen
    d.rectangle((x0, y0, x1, y1), fill=(16, 24, 34))
    for i in range(4):
        d.rounded_rectangle((x0 + 30, y0 + 34 + i * 52, x0 + 30 + [300, 220, 260, 180][i], y0 + 66 + i * 52), 8, fill=[(72, 148, 206), (66, 92, 118), (66, 92, 118), (82, 172, 112)][i])
    d.ellipse((x1 - 130, y0 + 60, x1 - 40, y0 + 150), outline=(82, 172, 112), width=14)
    x0, y0, x1, y1 = at("notice", 6, 4, 1, 1)
    d.rectangle((x0, y0, x1, y1), fill=(246, 244, 236))
    for i in range(6):
        d.line((x0 + 24, y0 + 20 + i * 16, x1 - 24 - (i * 37 % 70), y0 + 20 + i * 16), fill=(120, 122, 126), width=5)
    x0, y0, x1, y1 = at("dial", 7, 4, 1, 1)
    d.rectangle((x0, y0, x1, y1), fill=(26, 28, 32))
    text((x0 + x1) / 2, (y0 + y1) / 2, "000.0", 84, (140, 226, 160), False, u - 40)

    # shelves: rows of goods, each one row high and eight wide
    def shelf(name, r0, kind, seed):
        x0, y0, x1, y1 = at(name, 0, r0, 8, 1)
        for y in range(int(y0), int(y1) + 1):              # the shelf's pale back, in the shade of the board above it
            q = min(1.0, (y - y0) / (y1 - y0) / 0.55)
            d.line((x0, y, x1, y), fill=tuple(int(c * (0.58 + 0.42 * q)) for c in (164, 158, 146)))
        r = np.random.default_rng(seed)
        x = x0 + 4
        while x < x1 - 20:
            c = np.array([(176, 48, 40), (222, 160, 44), (40, 96, 150), (52, 122, 74), (232, 226, 210), (120, 62, 110), (222, 112, 48), (58, 60, 70)][r.integers(0, 8)])
            n, w, h = int(r.integers(2, 6)), int(r.integers(*{"packet": (44, 70), "bottle": (26, 34), "tin": (36, 48)}[kind])), int(v * r.uniform(*{"packet": (0.62, 0.92), "bottle": (0.74, 0.92), "tin": (0.44, 0.6)}[kind]))
            for _ in range(n):
                if x + w > x1 - 6:
                    break
                t = tuple(int(q) for q in np.clip(c * r.uniform(0.86, 1.08), 0, 255))
                pale = tuple(int(q) for q in np.clip(c * 0.4 + 150, 0, 255))
                dark = tuple(int(q * 0.62) for q in t)
                if kind == "bottle":
                    d.rounded_rectangle((x, y1 - h * 0.70, x + w, y1 - 2), 7, fill=t)
                    d.polygon([(x + 2, y1 - h * 0.68), (x + w - 2, y1 - h * 0.68), (x + w * 0.66, y1 - h * 0.88), (x + w * 0.34, y1 - h * 0.88)], fill=t)
                    d.rectangle((x + w * 0.32, y1 - h, x + w * 0.68, y1 - h * 0.86), fill=pale)
                    d.rectangle((x, y1 - h * 0.52, x + w, y1 - h * 0.24), fill=pale)
                elif kind == "tin":
                    d.rounded_rectangle((x, y1 - h, x + w, y1 - 2), 5, fill=t)
                    d.rectangle((x, y1 - h, x + w, y1 - h + 6), fill=(196, 198, 200)); d.rectangle((x, y1 - 8, x + w, y1 - 2), fill=(170, 172, 176))
                    d.ellipse((x + w * 0.2, y1 - h * 0.72, x + w * 0.8, y1 - h * 0.3), fill=pale)
                else:
                    d.rectangle((x, y1 - h, x + w, y1 - 2), fill=t)
                    d.rectangle((x + w * 0.12, y1 - h * 0.86, x + w * 0.88, y1 - h * 0.60), fill=pale)
                    d.ellipse((x + w * 0.24, y1 - h * 0.48, x + w * 0.76, y1 - h * 0.14), fill=dark)
                d.line((x + w, y1 - h * 0.7, x + w, y1), fill=dark, width=3)
                x += w + 4
            x += int(r.integers(2, 14))
    for i, kd in enumerate(("packet", "bottle", "tin", "packet", "bottle", "tin", "packet")):
        shelf("shelf%d" % i, 8 + i, kd, 60 + i)
    x0, y0, x1, y1 = at("oilcans", 4, 5, 4, 1)
    d.rectangle((x0, y0, x1, y1), fill=(46, 44, 42))
    x = x0 + 8
    for i in range(12):
        c = [(34, 88, 142), (196, 60, 40), (228, 178, 52), (62, 66, 74)][i % 4]
        d.rounded_rectangle((x, y0 + 30, x + 70, y1 - 2), 9, fill=c)
        d.rectangle((x + 8, y0 + 12, x + 28, y0 + 32), fill=(24, 24, 26))
        d.rounded_rectangle((x + 36, y0 + 38, x + 62, y0 + 62), 6, fill=(46, 44, 42))
        d.rectangle((x + 8, y0 + 72, x + 62, y1 - 14), fill=(238, 234, 222))
        x += 84
    im = im.resize((S, S), Image.LANCZOS)
    return np.asarray(im, float) / 255 * 0.95, np.dstack([np.full((S, S), 0.5), np.full((S, S), 0.5), np.full((S, S), 0.35)])


def main(src, out, only=()):
    os.makedirs(out, exist_ok=True)
    rows = (len(LAYERS) + 3) // 4
    A, N = Image.new("RGB", (4 * S, rows * S)), Image.new("RGB", (4 * S, rows * S))
    if only:
        A.paste(Image.open(out + "/buildings_albedo.jpg"), (0, 0))
        N.paste(Image.open(out + "/buildings_surface.jpg"), (0, 0))
    for i, name in enumerate(LAYERS):
        if only and name not in only:
            continue
        if name in SOURCES:
            a, n = photo(src, *SOURCES[name])
        else:
            a, n = {"paint": paint, "glass": glass, "hedge": lambda: hedge(src), "signs": signs, "concrete": lambda: concrete(src), "tiles": tiles, "signs2": signs2}[name]()
        at = (i % 4 * S, i // 4 * S)
        A.paste(Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype("u1")), at)
        N.paste(Image.fromarray((np.clip(n, 0, 1) * 255 + 0.5).astype("u1")), at)
    A.save(out + "/buildings_albedo.jpg", quality=92, subsampling=0)
    N.save(out + "/buildings_surface.jpg", quality=92, subsampling=0)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3:])
