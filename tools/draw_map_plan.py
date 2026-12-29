#!/usr/bin/env python3
"""Draws the Friendvale map plan (top-down) as docs/map/map-plan.png. Coordinates are metres, origin south-west."""
import json
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAP = json.load(open(os.path.join(ROOT, "Assets", "_Friendvale", "Data", "World", "map.json")))

SIZE_M = 2048
PX = 0.75
MARGIN = 40
W = int(SIZE_M * PX) + MARGIN * 2
LEGEND_H = 430
H = W + LEGEND_H

FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
f_small = ImageFont.truetype(FONT, 18)
f_mid = ImageFont.truetype(BOLD, 21)
f_big = ImageFont.truetype(BOLD, 30)


def p(x, y):
    return (MARGIN + x * PX, MARGIN + (SIZE_M - y) * PX)


img = Image.new("RGB", (W, H), (250, 248, 240))
d = ImageDraw.Draw(img)

# land
d.rectangle([p(0, SIZE_M), p(SIZE_M, 0)], fill=(176, 206, 130))

# highlands in the north
for i, (col, y0) in enumerate([((160, 180, 120), 1640), ((140, 150, 115), 1760), ((168, 160, 150), 1880)]):
    pts = [p(0, SIZE_M)] + [p(x, y0 + 50 * math.sin(x / 170 + i)) for x in range(0, SIZE_M + 1, 32)] + [p(SIZE_M, SIZE_M)]
    d.polygon(pts, fill=col)

# forests
def blob(cx, cy, r, col, seed):
    pts = [p(cx + r * (1 + 0.18 * math.sin(a * 3 + seed)) * math.cos(a), cy + r * (1 + 0.18 * math.cos(a * 2 + seed)) * math.sin(a)) for a in [i * math.pi / 24 for i in range(48)]]
    d.polygon(pts, fill=col)

for cx, cy, r, s in [(330, 1640, 190, 1), (160, 1150, 120, 2), (1820, 1350, 170, 3), (1450, 1820, 140, 4), (330, 380, 120, 5), (1520, 700, 90, 6)]:
    blob(cx, cy, r, (104, 150, 84), s)

# fields (patchwork) around villages
for cx, cy in [(620, 760), (760, 600), (1500, 1520), (1720, 1080), (950, 1640)]:
    for k in range(4):
        x0, y0 = cx - 110 + (k % 2) * 110, cy - 90 + (k // 2) * 90
        cols = [(214, 196, 120), (196, 214, 120), (230, 180, 200), (240, 214, 110)]
        d.rectangle([p(x0, y0 + 80), p(x0 + 100, y0)], fill=cols[k])

# sea and coast in the south
coast = [p(x, 210 + 45 * math.sin(x / 140) + (90 if 1450 < x < 1820 else 0) * math.sin((x - 1450) / 370 * math.pi)) for x in range(0, SIZE_M + 1, 16)]
d.polygon([p(0, 0)] + coast + [p(SIZE_M, 0)], fill=(110, 170, 215))
d.line(coast, fill=(236, 222, 170), width=6)

# lake
blob(440, 1160, 150, (110, 170, 215), 7)

# river: waterfall -> town -> sea
river = [(1150, 1830), (1150, 1700), (1090, 1500), (1060, 1300), (1110, 1120), (1130, 900), (1230, 700), (1330, 450), (1400, 230)]
d.line([p(*q) for q in river], fill=(110, 170, 215), width=12, joint="curve")

# roads from the map data (built ones darker)
kind_col = {"main": (120, 105, 90), "lane": (150, 132, 110), "street": (120, 105, 90), "flyover": (190, 90, 50)}
for r in sorted(MAP["roads"], key=lambda r: r["built"]):
    col = kind_col[r["kind"]] if r["built"] else tuple(min(255, c + 40) for c in kind_col[r["kind"]])
    d.line([p(q["x"], q["z"]) for q in r["points"]], fill=col, width=9 if r["kind"] == "main" else 5, joint="curve")

villages = [(v["id"], v["name"] if v["openAtStart"] else "", v["x"], v["z"], v["openAtStart"]) for v in MAP["villages"]]
lane = (175, 160, 140)
ring_r = 560
for n, name, x, y, open_ in villages:
    if any(r["built"] and any(math.hypot(q["x"] - x, q["z"] - y) < 120 for q in r["points"]) for r in MAP["roads"]):
        continue  # already has its road in the data
    a = math.atan2((y - 1024) / 0.92, x - 1024)
    rx, ry = 1024 + ring_r * math.cos(a), 1024 + ring_r * 0.92 * math.sin(a)
    d.line([p(rx, ry), p(x, y)], fill=lane, width=4)

# town: every plot, so the plan shows how it is laid out
t = MAP["town"]
q = t["square"]
d.rectangle([p(q["x"] - q["width"] / 2, q["z"] + q["depth"] / 2), p(q["x"] + q["width"] / 2, q["z"] - q["depth"] / 2)], fill=(140, 180, 100))
for o in t["plots"]:
    turned = round(o["yaw"] / 90) % 2 == 1
    w, h = (o["depth"], o["width"]) if turned else (o["width"], o["depth"])
    a = math.radians(o["yaw"])
    cx, cz = o["x"] + math.sin(a) * o["depth"] / 2, o["z"] + math.cos(a) * o["depth"] / 2  # x, z is the middle of the street side
    home = not o["building"].startswith(("shop", "town", "school"))
    d.rectangle([p(cx - w / 2 + 1, cz + h / 2 - 1), p(cx + w / 2 - 1, cz - h / 2 + 1)], fill=(231, 214, 186) if home else (222, 160, 120))
d.text(p(t["x"], t["z"] + t["radius"] + 25), "Friendvale Town", font=f_mid, fill=(80, 50, 30), anchor="mm", align="center")

# villages
for n, name, x, y, open_ in villages:
    r = 26
    cx, cy = p(x, y)
    if open_:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(255, 250, 235), outline=(200, 80, 50), width=5)
        d.text((cx, cy), str(n), font=f_mid, fill=(200, 80, 50), anchor="mm")
        d.text((cx, cy + r + 4), name, font=f_mid, fill=(40, 40, 40), anchor="ma", stroke_width=3, stroke_fill=(255, 255, 255))
    else:
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(235, 235, 235), outline=(140, 140, 140), width=4)
        d.text((cx, cy), str(n), font=f_mid, fill=(120, 120, 120), anchor="mm")

# landmarks from the map data
landmarks = [("ABCDEFGHIJKLMNOPQRSTUVWXYZ"[l["id"] - 1], l["name"], l["x"], l["z"]) for l in MAP["landmarks"]]
for k, name, x, y in landmarks:
    cx, cy = p(x, y)
    d.regular_polygon((cx, cy, 20), 3, fill=(60, 90, 160), outline=(255, 255, 255))
    d.text((cx, cy + 3), k, font=f_small, fill=(255, 255, 255), anchor="mm")

# cell grid (128 m)
for i in range(0, SIZE_M + 1, 128):
    d.line([p(i, 0), p(i, SIZE_M)], fill=(255, 255, 255), width=1)
    d.line([p(0, i), p(SIZE_M, i)], fill=(255, 255, 255), width=1)
d.rectangle([p(0, SIZE_M), p(SIZE_M, 0)], outline=(90, 90, 90), width=3)

# compass and scale
d.text((W - MARGIN - 30, MARGIN + 10), "N", font=f_big, fill=(40, 40, 40), anchor="mt")
d.line([(W - MARGIN - 30, MARGIN + 75), (W - MARGIN - 30, MARGIN + 45)], fill=(40, 40, 40), width=4)
x0, y0 = MARGIN + 20, W - MARGIN - 30
d.line([(x0, y0), (x0 + 500 * PX, y0)], fill=(40, 40, 40), width=5)
d.text((x0 + 250 * PX, y0 - 8), "500 m", font=f_small, fill=(40, 40, 40), anchor="mb")

# legend
y = W + 10
d.text((MARGIN, y), "Friendvale map plan  ·  2 km x 2 km  ·  256 cells of 128 m (white grid)", font=f_big, fill=(30, 30, 30))
y += 48
col1 = ["1 Lakeside: lake shore, jetty", "2 Meadowbrook: flower meadows", "3 Orchard Hill: fruit orchards", "4 Pinewood: forest edge cabins",
        "5 Millrace: riverside water mill", "6 Shell Cove: seaside, beach", "7 Vineyard: sunny slopes", "8 Highpasture: hill farms"]
col2 = ["A Lighthouse   B Windmill Hill", "C Waterfall   D Old Stone Bridge", "E Lookout Tower   F Mirror Lake", "G Harbour",
        "Grey 9-12: extra villages, open as more", "friends join; when all are taken,", "new friends join as guests", "Orange-brown: flyover. Town: homes pale, shops darker"]
for i, t in enumerate(col1):
    d.text((MARGIN, y + i * 40), t, font=f_mid, fill=(40, 40, 40))
for i, t in enumerate(col2):
    d.text((MARGIN + W // 2, y + i * 40), t, font=f_mid, fill=(40, 40, 40))

out = sys.argv[1] if len(sys.argv) > 1 else "map-plan.png"
img.save(out, optimize=True)
print(out, img.size)
