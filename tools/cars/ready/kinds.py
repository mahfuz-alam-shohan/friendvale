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


def seats(car):
    v, _, _, t, m = car.soup("Body")
    k = np.char.startswith(m.astype(str), "Seat")
    r, q = Rays(v, t[k]), v[np.unique(t[k])]
    st = car.at["Steering_Wheel"][:3, 3]
    out = []
    for x, z in ((st[0], st[2] - .56), (-st[0], st[2] - .56), (st[0], q[:, 2].min() + .46), (-st[0], q[:, 2].min() + .46)):
        O = np.array([[x + a, st[1] + .05, z + b] for a in (-.08, 0, .08) for b in (-.06, 0, .06)])
        i, d, *_ = r.hit(O, np.tile([0, -1., 0], (9, 1)))
        out.append(dict(x=round(float(-x), 2), y=round(float(np.median(O[i >= 0, 1] - d[i >= 0])), 2), z=round(float(z), 2)))
    return out


if __name__ == "__main__":
    kinds, rows = [], ""
    for i, name, f, top, pull, colours in KINDS:
        c = Car(f"{sys.argv[1]}/{f}.glb")
        kinds.append(dict(id=i, name=name, file=f.replace("-", "_"), topSpeed=top, pull=pull, brake=9, colours=colours, seats=seats(c)))
        rows += f"| {i} | {c.credit}, changed |\n"
        print(name, kinds[-1]["seats"])
    json.dump(dict(kinds=kinds), open(ART + "/Resources/Cars/kinds.json", "w"), indent=2)
    s = open(ART + "/LICENCES.md").read()
    a, b = s.index("|---|---|\n") + 10, s.index("\nChanges made")
    open(ART + "/LICENCES.md", "w").write(s[:a] + rows + s[b:])
