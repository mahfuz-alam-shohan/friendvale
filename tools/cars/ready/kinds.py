"""Writes kinds.json and the licence list: names, colours, how fast, and where people sit (found with rays on the maker's seats).
python3 kinds.py folder-with-glb-files"""
import json
import os
import sys

import numpy as np

from source import Car
from trim import Rays

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/_Friendvale/Art/Cars")
#        id, name in the game, file, top speed m/s, pull m/s2, colours
KINDS = [("sedan", "Aldren", "executive-sedan", 40, 3.8, ["#1B3F78", "#B9BEC4", "#1A1C1F", "#7A1420", "#E9EAE6", "#3F4B45"]),
         ("sport", "Corvane", "sport-sedan", 46, 5.0, ["#8E9399", "#17181B", "#24427C", "#9B1B1E", "#E9EAE6"]),
         ("hatch", "Pippin", "hot-hatchback", 42, 4.2, ["#B3201F", "#E9EAE6", "#1F5C8C", "#D8A020", "#2B2D30"]),
         ("suv", "Halvard", "luxury-suv", 38, 3.4, ["#E4E2DA", "#20231F", "#3B4A3C", "#5A2A22", "#8D939A"]),
         ("electric", "Lumen", "electric-fastback", 42, 4.8, ["#1F6E72", "#E9EAE6", "#4A4E55", "#7D8FA6", "#16181B"]),
         ("coupe", "Ravelle", "grand-tourer", 48, 5.4, ["#6E1424", "#0F2E22", "#B9BEC4", "#1A1C1F", "#C9B58A"])]


# Kinds of paint, all 0 to 1: how smooth, how much metal in the paint, how much dust.
FINISHES = [dict(id=i, smooth=s, flakes=f, dust=d) for i, s, f, d in (("matt", .36, 0, 0), ("satin", .5, .3, 0), ("solid", .74, 0, 0), ("used", .46, 0, 1.), ("lacquer", .97, 1., 0))]
FINISH = "lacquer"


def seats(car):
    """The driver first: where the hips are, how far the backrest leans (radians) and how low the roof is."""
    v, _, _, t, m = car.soup("Body")
    names = m.astype(str)
    k = np.char.startswith(names, "Seat")
    r, rest = Rays(v, t[k]), Rays(v, t[~k])
    st = car.at["Steering_Wheel"][:3, 3]
    q = v[np.unique(t[k])]
    out, leans, roofs = [], [], []

    def ray(rays, places, way):
        i, d, *_ = rays.hit(np.array(places, float), np.tile(np.array(way, float), (len(places), 1)))
        return np.where(i >= 0, d, np.nan)
    for x, z in ((st[0], st[2] - .5), (-st[0], st[2] - .5), (st[0], q[:, 2].min() + .5), (-st[0], q[:, 2].min() + .5)):
        y = st[1] + .05 - np.nanmedian(ray(r, [[x + a, st[1] + .05, z + b] for a in (-.08, 0, .08) for b in (-.06, 0, .06)], [0, -1, 0]))
        high = np.array([.14, .24, .34, .44, .54])
        back = z + .1 - ray(r, [[x, y + h, z + .1] for h in high], [0, 0, -1])
        ok = np.isfinite(back) & (back > z - .6)
        slope, foot = np.polyfit(high[ok], back[ok], 1)
        if slope > -.1: continue                   # no backrest there: only for bags
        hip = foot + slope * .1 + .15
        roof = y + .5 + np.nanmin(ray(rest, [[x + a, y + .5, hip - .16 + b] for a in (-.06, .06) for b in (-.12, 0, .08)], [0, 1, 0]))
        out.append(dict(x=round(float(-x), 2), y=round(float(y), 2), z=round(float(hip), 2)))
        leans.append(round(float(np.arctan(-slope)), 2))
        roofs.append(round(float(roof), 2))
    return dict(seats=out, leans=leans, roofs=roofs)


if __name__ == "__main__":
    kinds, rows = [], ""
    for i, name, f, top, pull, colours in KINDS:
        c = Car(f"{sys.argv[1]}/{f}.glb")
        kinds.append(dict(id=i, name=name, file=f.replace("-", "_"), finish=FINISH, topSpeed=top, pull=pull, brake=9, colours=colours, **seats(c)))
        rows += f"| {i} | {c.credit}, changed |\n"
        print(name, [(*s.values(), a, b) for s, a, b in zip(*(kinds[-1][k] for k in ("seats", "leans", "roofs")))])
    json.dump(dict(finishes=FINISHES, kinds=kinds), open(ART + "/Resources/Cars/kinds.json", "w"), indent=2)
    s = open(ART + "/LICENCES.md").read()
    a, b = s.index("|---|---|\n") + 10, s.index("\nChanges made")
    open(ART + "/LICENCES.md", "w").write(s[:a] + rows + s[b:])
