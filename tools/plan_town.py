#!/usr/bin/env python3
"""Writes the town's first plan into map.json: its roads, the flyover, the square and every plot.
The map file is the truth from then on: change a plot or a road there (or here, and run this again).
Plot ids are fixed by their place in the list below, so keep the order and add new ones at the end.

Usage: python3 -I tools/plan_town.py   (from the repo's top folder)"""
import json
import math

PATH = "Assets/_Friendvale/Data/World/map.json"
m = json.load(open(PATH))

W2, W1, MID, E1, E2 = 880, 960, 1024, 1088, 1168
S, A, B, C = 884, 966, 1082, 1158


def road(i, name, kind, width, pts):
    return dict(id=i, name=name, kind=kind, width=width, points=[dict(x=p[0], z=p[1], h=p[2] if len(p) > 2 else 0) for p in pts], built=True)


def deck(x0, x1, top, flat):
    """Flyover points: an even, eased climb to `top`, level over the middle `flat` metres."""
    mid, pts = (x0 + x1) / 2, []
    n = 24
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        t = min(1.0, max(0.0, ((x1 - x0) / 2 - abs(x - mid)) / ((x1 - x0 - flat) / 2)))
        pts.append((round(x, 2), S, round(top * (t * t * (3 - 2 * t)), 3)))
    return pts


new = [
    road(1, "Station Road", "main", 7, [(W2, S), (820, 876), (770, 840), (742, 785), (718, 738), (680, 720)]),
    road(4, "Main Street", "street", 7, [(MID, B), (MID, C)]),
    road(5, "Main Street", "street", 7, [(MID, A), (MID, 812)]),
    road(30, "Station Road", "street", 7, [(W2, S), (906, S)]),
    road(31, "Station Road", "flyover", 7, deck(906, 1142, 6.6, 30)),
    road(32, "Station Road", "street", 7, [(1142, S), (E2, S)]),
    road(33, "Hillside Lane", "main", 7, [(E2, S), (1215, 890), (1250, 925), (1262, 985), (1262, 1060), (1246, 1120), (1214, 1150), (E2, C)]),
    road(34, "Maple Street", "street", 7, [(x, A) for x in (W2, W1, MID, E1, E2)]),
    road(35, "Garden Street", "street", 7, [(x, B) for x in (W2, W1, MID, E1, E2)]),
    road(36, "Orchard Lane", "street", 7, [(x, C) for x in (W2, MID, E2)]),
    road(37, "Willow Lane", "street", 7, [(W2, z) for z in (S, A, B, C)]),
    road(38, "Park Row", "street", 7, [(W1, A), (W1, B)]),
    road(39, "Bell Street", "street", 7, [(E1, A), (E1, B)]),
    road(40, "Meadow Lane", "street", 7, [(E2, z) for z in (S, A, B, C)]),
    road(41, "Mill Lane", "lane", 4, [(MID, 812), (1012, 772), (962, 745), (892, 750), (832, 795), (770, 840)]),
]
ids = {r["id"] for r in new} | {6}   # road 6, the old east street, is gone for good
m["roads"] = sorted([r for r in m["roads"] if r["id"] not in ids] + new, key=lambda r: r["id"])

EDGE = 7.35   # from a street's middle to the plots
WALL = dict(cream="#F3E6C8", white="#F6F4EE", sage="#CDD6BC", sky="#C3D6DF", butter="#F3E0AE", blush="#EECFBF", greige="#DDD4C6",
            blue="#A9BDCD", sea="#C4DED4", terra="#E6B498", lilac="#D9D2E0", grey="#D6D9D8")
ROOF = dict(plain="#FFFFFF", warm="#E9CDB8", brown="#C9B3A2", slate="#B4BFCA", grey="#CACACA", moss="#B9C2B0", dark="#9AA2AC")
ACC = dict(green="#2F5D50", red="#7E302B", blue="#2C4A6E", teal="#4C8190", ochre="#BF8640", plum="#5B4A6B", ink="#39424E")
# kind -> its paint sets
LOOKS = dict(
    cottage=[("cream", "plain", "green"), ("sky", "warm", "blue"), ("blush", "plain", "teal")],
    lhouse=[("sage", "brown", "ink"), ("blue", "slate", "red"), ("white", "grey", "green")],
    bungalow=[("butter", "plain", "green"), ("white", "warm", "blue"), ("terra", "plain", "ink")],
    craftsman=[("grey", "brown", "red"), ("sage", "moss", "ochre"), ("blue", "dark", "ochre")],
    crossgable=[("white", "slate", "blue"), ("cream", "grey", "green"), ("greige", "dark", "red")],
    tcottage=[("lilac", "slate", "plum"), ("cream", "dark", "teal"), ("sea", "grey", "blue")],
    ranch=[("white", "brown", "green"), ("butter", "slate", "red"), ("greige", "moss", "blue")],
    monopitch=[("white", "plain", "ink"), ("grey", "plain", "teal")],
    flatmodern=[("white", "plain", "ink"), ("greige", "plain", "ochre")],
    stonecottage=[("cream", "slate", "green"), ("white", "moss", "red")],
    gablefront=[("sky", "slate", "red"), ("butter", "brown", "green"), ("blush", "grey", "plum")],
    ushape=[("white", "plain", "blue"), ("sea", "warm", "green"), ("cream", "plain", "red")],
    gambrel=[("cream", "brown", "green"), ("grey", "slate", "blue")],
)
SHOPS = dict(shop_bakery=("white", "plain", "red"), shop_cafe=("cream", "plain", "green"), shop_market=("white", "plain", "green"), shop_florist=("sage", "moss", "plum"),
             shop_books=("white", "slate", "blue"), shop_post=("white", "slate", "red"), shop_clinic=("white", "plain", "teal"), shop_toys=("butter", "plain", "ochre"),
             shop_barber=("sky", "dark", "ink"), shop_tools=("greige", "brown", "ochre"))
FENCES = ["picket", "hedge", "wall", "picket", "iron", "hedge", "none"]
plots, used = [], {}


def plot(building, x, z, yaw, width, depth, setback=8.0, fence=None, drive=None, mirror=None):
    i = len(plots) + 1
    used[building] = used.get(building, -1) + 1
    if building in LOOKS:
        w, r, a = LOOKS[building][used[building] % len(LOOKS[building])]
    else:
        w, r, a = SHOPS.get(building, ("cream", "grey", "green"))
    plots.append(dict(id=i, building=building, x=round(x, 2), z=round(z, 2), yaw=yaw, width=round(width, 2), depth=round(depth, 2), setback=setback,
                      mirror=(i * 7) % 3 == 0 if mirror is None else mirror, wall=WALL[w], roof=ROOF[r], accent=ACC[a],
                      fence=fence or FENCES[(i * 5) % len(FENCES)], drive=drive or ("left" if i % 2 else "right")))


def row(kinds, a, b, line, yaw, depth, **k):
    """A row of plots along a street between a and b. line: the front edge; yaw: which way they face."""
    w = (b - a) / len(kinds)
    for n, kind in enumerate(kinds):
        c = a + w * (n + 0.5)
        x, z = (c, line) if yaw in (0, 180) else (line, c)
        plot(kind, x, z, yaw, w, depth, **k)


shop = dict(setback=3.2, fence="none", drive="none", mirror=False)
back = (W1 - W2) / 2 - EDGE
# Shops on both sides of the square, facing it, with houses back to back behind them.
row(["shop_bakery", "shop_cafe", "shop_market", "shop_books"], A + EDGE, B - EDGE, W1 - EDGE, 270, back, **shop)
row(["shop_florist", "shop_post", "shop_toys", "shop_barber"], A + EDGE, B - EDGE, E1 + EDGE, 90, back, **shop)
row(["lhouse", "bungalow", "cottage"], A + EDGE, B - EDGE, W2 + EDGE, 90, back)
row(["gambrel", "tcottage", "ushape"], A + EDGE, B - EDGE, E2 - EDGE, 270, back)
# Garden Street, north side, and Orchard Lane, south side.
deep = (C - B) / 2 - EDGE
row(["crossgable", "cottage", "craftsman", "bungalow"], W2 + EDGE, MID - EDGE, B + EDGE, 0, deep)
row(["stonecottage", "lhouse", "monopitch", "gablefront"], MID + EDGE, E2 - EDGE, B + EDGE, 0, deep)
row(["ranch", "gablefront", "ushape", "stonecottage"], W2 + EDGE, MID - EDGE, C - EDGE, 180, deep)
row(["bungalow", "craftsman", "crossgable", "cottage"], MID + EDGE, E2 - EDGE, C - EDGE, 180, deep)
# Orchard Lane, north side: homes, a playground and the school.
row(["tcottage", "gambrel", "lhouse"], W2 - 14, 966, C + EDGE, 0, 35)
plot("playground", 984, C + EDGE, 0, 34, 35, fence="picket", drive="none")
plot("school", 1026, C + EDGE, 0, 48, 38, setback=10, fence="iron", drive="none", mirror=False)
row(["flatmodern", "ranch", "crossgable"], 1052, 1150, C + EDGE, 0, 35)
# Willow Lane, west side, looking over the country.
row(["craftsman", "ushape", "stonecottage", "ranch", "gablefront", "bungalow", "monopitch"], 906, 1140, W2 - EDGE, 270, 36)
# Meadow Lane, east side.
row(["cottage", "flatmodern", "gambrel", "lhouse", "tcottage", "crossgable"], 934, 1138, E2 + EDGE, 90, 33)
# Maple Street, south side; the flyover's green belt lies behind.
row(["shop_clinic"], W2 + EDGE, W2 + EDGE + 30, A - EDGE, 180, 33, **shop)
row(["gablefront", "craftsman", "cottage"], W2 + EDGE + 30, MID - EDGE, A - EDGE, 180, 33)
row(["bungalow", "stonecottage", "ushape"], MID + EDGE, E2 - EDGE - 30, A - EDGE, 180, 33)
row(["shop_tools"], E2 - EDGE - 30, E2 - EDGE, A - EDGE, 180, 33, **shop)
# Main Street beyond the flyover.
row(["lhouse"], 818, 858, MID - EDGE, 270, 36)
row(["ranch"], 818, 858, MID + EDGE, 90, 36)

t = m["town"]
t.update(x=1024, z=1024, radius=215, plazaSize=60, square=dict(x=1024, z=1024, width=E1 - W1 - 2 * EDGE, depth=B - A - 2 * EDGE), plots=plots)
moves = {1: (690, 965), 6: (1000, 1345), 7: (1375, 950), 9: (1150, 735)}
for a in m["lands"]:
    if a["id"] in moves:
        a["x"], a["z"] = moves[a["id"]]
m["dataVersion"] = 3
json.dump(m, open(PATH, "w"), indent=1)
print(len(plots), "plots,", sum(p["building"] in LOOKS for p in plots), "houses,", len({p["building"] for p in plots}), "kinds;", len(m["roads"]), "roads")
