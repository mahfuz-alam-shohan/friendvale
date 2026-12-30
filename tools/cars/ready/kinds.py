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
KINDS = [("sedan", "Aldren", "executive-sedan", 40, 3.8, ["#27467A", "#6E747A", "#25272A", "#7E1A2A", "#EBECEB", "#2C6249"]),
         ("sport", "Corvane", "sport-sedan", 46, 5.0, ["#6E747A", "#25272A", "#27467A", "#7E1A2A", "#EBECEB"]),
         ("hatch", "Pippin", "hot-hatchback", 42, 4.2, ["#25272A", "#7E1A2A", "#EBECEB", "#27467A", "#8C9298"]),
         ("suv", "Halvard", "luxury-suv", 38, 3.4, ["#EBECEB", "#25272A", "#2C6249", "#5E4334", "#8C9298"]),
         ("electric", "Lumen", "electric-fastback", 42, 4.8, ["#2A6348", "#EBECEB", "#6E747A", "#27467A", "#25272A"]),
         ("coupe", "Ravelle", "grand-tourer", 48, 5.4, ["#8A1A2C", "#2A6348", "#B4B9BD", "#25272A", "#27467A"])]


# Kinds of paint, 0 to 1: how smooth, how much metal in the paint. Dust is each car's own (CarLook.cs) and lies on any of them.
FINISHES = [dict(id="matt", smooth=.36, flakes=0), dict(id="satin", smooth=.5, flakes=.3), dict(id="plain", smooth=.74, flakes=0)]
FINISH = "matt"
DUSTING = dict(road=14000, earth=2500, grass=1300)      # metres until a clean car is as dusty as it gets


# How each drives (CarSetup in Code/Runtime/Cars/CarDrive.cs says what the numbers mean); tools/cars/drive measures it.
DRIVE = {"sedan": dict(weight=1650, middle=0.5, springs=1.35, roll=0.25, front=0.5, rearGrip=1.1, grip=1.04, lockAngle=35, steerTime=0.13),
         "sport": dict(weight=1620, middle=0.47, springs=1.6, roll=0.4, front=0.35, rearGrip=1.09, grip=1.1, lockAngle=34, steerTime=0.115),
         "hatch": dict(weight=1350, middle=0.5, springs=1.5, roll=0.35, front=0.8, rearGrip=1.12, grip=1.05, lockAngle=36, steerTime=0.115),
         "suv": dict(weight=2150, middle=0.64, springs=1.25, roll=0.45, front=0.5, rearGrip=1.12, grip=0.98, lockAngle=35, steerTime=0.15),
         "electric": dict(weight=1950, middle=0.43, springs=1.45, roll=0.3, front=0.45, rearGrip=1.1, grip=1.06, lockAngle=35, steerTime=0.12),
         "coupe": dict(weight=1580, middle=0.45, springs=1.6, roll=0.4, front=0.3, rearGrip=1.09, grip=1.12, lockAngle=34, steerTime=0.11)}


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
        kinds.append(dict(id=i, name=name, file=f.replace("-", "_"), finish=FINISH, topSpeed=top, pull=pull, brake=10, drive=DRIVE[i], colours=colours, **seats(c)))
        rows += f"| {i} | {c.credit}, changed |\n"
        print(name, [(*s.values(), a, b) for s, a, b in zip(*(kinds[-1][k] for k in ("seats", "leans", "roofs")))])
    json.dump(dict(finishes=FINISHES, dusting=DUSTING, kinds=kinds), open(ART + "/Resources/Cars/kinds.json", "w"), indent=2)
    s = open(ART + "/LICENCES.md").read()
    a, b = s.index("|---|---|\n") + 10, s.index("\nChanges made")
    open(ART + "/LICENCES.md", "w").write(s[:a] + rows + s[b:])
