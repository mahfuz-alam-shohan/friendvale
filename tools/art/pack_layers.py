"""Makes the building texture array: 20 surfaces of 1024 px in one 4 x 5 sheet Unity cuts into layers.
buildings_albedo.jpg: colour with the small shadows (ambient occlusion) already in it.
buildings_surface.jpg: red and green are the bumps (normal x, y), blue is how shiny it is.
Source photos: CC0 from Poly Haven and ambientCG, fetched on the art-lab branch (see docs/art-credits.md).

Usage: python3 pack_layers.py <folder with the fetched textures> <output folder>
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
    soil=("winter_leaves", 0.27, 0.6, 0.05, 1.0))

# The average colour a photo is brought to, where the scan's own hue is off.
TINT = {"Grass005": (82, 110, 50),
        # Pale things carry some warmth: in full sun a neutral light grey comes out as plain white.
        "white_stucco": (204, 199, 188), "WoodSiding009": (200, 195, 184), "PavingStones126A": (152, 142, 126), "asphalt_04": (94, 91, 87)}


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


def main(src, out):
    os.makedirs(out, exist_ok=True)
    A, N = Image.new("RGB", (4 * S, 5 * S)), Image.new("RGB", (4 * S, 5 * S))
    for i, name in enumerate(LAYERS):
        if name in SOURCES:
            a, n = photo(src, *SOURCES[name])
        else:
            a, n = {"paint": paint, "glass": glass, "hedge": lambda: hedge(src), "signs": signs}[name]()
        at = (i % 4 * S, i // 4 * S)
        A.paste(Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype("u1")), at)
        N.paste(Image.fromarray((np.clip(n, 0, 1) * 255 + 0.5).astype("u1")), at)
    A.save(out + "/buildings_albedo.jpg", quality=91, subsampling=0)
    N.save(out + "/buildings_surface.jpg", quality=92, subsampling=0)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
