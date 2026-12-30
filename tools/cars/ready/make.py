"""A ready-made car, made light for the game. python3 make.py car.glb name [finish]

Writes name.bytes, name_color.png and name_surface.png into Art/Cars/Resources/Cars. Needs numpy, scipy, scikit-image, pillow,
moderngl, trimesh, embreex, shapely, xatlas and meshoptimizer for node (see ../lighten.mjs). About five minutes a car."""
import os
import pickle
import sys
import time
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

import light
import pack
import paint
import tidy
from source import Car
from trim import Rays, face

OUT = os.environ.get("CAR_OUT") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/_Friendvale/Art/Cars/Resources/Cars")
JOBS = {"ext": lambda c: light.outside(c, 2300, 400), "int": lambda c: light.inside(c, 1900, light.head(c)), "wheel": lambda c: light.spokes(c, 330), "tyre": light.tyre,
        "cap": light.cap, "steer": lambda c: light.direct(c, "Steering_Wheel", None, 260), "wiper": lambda c: light.direct(c, "Body", {"Wiper"}, 40, .0002, .1)}
SCALE = dict(ext=1, away=.3, int=.5, wheel=1.1, tyre=.7, rim=.9, cap=.6, steer=.8, wiper=.4)


def job(a):
    t, r = time.time(), JOBS[a[1]](Car(a[0]))
    print(a[1], round(time.time() - t), "s", flush=True)
    return a[1], r


def looked_at(car, part, head, screens):
    """How much of the sheet each triangle of the cabin gets: dashboard, console, wheel side and seats most, floor, roof and corners little."""
    V, T = part[:2]
    c, n = V[T].mean(1), face(V, T)[0]
    y, z = c[:, 1] - np.max(np.array(head)[..., 1]), c[:, 2] - np.max(np.array(head)[..., 2])
    k = np.full(len(T), .44)
    k[(np.abs(c[:, 0]) < .22) & (y < -.2) & (y > -.75) & (n[:, 1] > .2)] = .8                           # console
    k[(y > .12) | (y < -.78) | (np.abs(c[:, 0]) > .62) & (n[:, 1] < -.2)] = .28                         # roof, floor
    k[(z < -.9) & (k == .44)] = .34                                                                     # far back
    lo, hi = screens.min(0), screens.max(0)
    k[(np.abs(c[:, 0]) < .78) & (c[:, 1] < hi[1] + .04) & (c[:, 1] > lo[1] - .24) & (n[:, 2] < -.1) & (c[:, 2] > lo[2] - .2)] = 1.1       # dashboard
    # The seats' middle has a fine woven pattern: only near 3 mm a pixel or better does it show.
    v, _, _, t, m = car.soup("Body")
    i, d, *_ = Rays(v, t).hit(c + n * .03, -n, .06)
    k[[a >= 0 and str(m[a]).startswith(("Seat_Insert", "Seat_Cloth")) for a in i]] = 1.3
    return k


def main(path, name, size=2048):
    car = Car(path)
    with ProcessPoolExecutor(3) as ex:
        r = dict(ex.map(job, [(path, k) for k in JOBS]))
    r["ext"], r["away"] = r["ext"][:4], r["ext"][4]
    r["tyre"], r["rim"] = r["tyre"]
    q = car.soup("Body", keep={"Screens"})
    screens = q[0][q[3]].reshape(-1, 3)
    parts = paint.lay_out({k: (*r[k][:3], looked_at(car, r[k], light.head(car), screens) if k == "int" else SCALE[k]) for k in SCALE if k in r}, size)
    v, _, _, t, m = car.soup("Body")
    solid = Rays(v, t[~np.isin(m, list(light.CLEAR | light.PLATES))])
    wv, _, _, wt, wm = car.soup("Wheel_FL")
    wr = Rays(wv, wt)
    sv, _, _, st, _ = car.soup("Steering_Wheel")
    rubber = {k for k in np.unique(wm) if k.startswith(("Tyre", "Sidewall", "Tread"))}
    body, wheel = paint.Maker(car, "Body", drop=light.PLATES | {"Wiper"}), paint.Maker(car, "Wheel_FL")
    spokes = {k for k in np.unique(wm) if k.startswith(("Alloy", "Cap", "Bolt", "Chrome", "Paint", "Hub"))}
    makers = dict(ext=(body, .012, .14, solid, .7), int=(body, .03, .10, solid, .6), away=(body, .02, .2, solid, .7), wheel=(paint.Maker(car, "Wheel_FL", keep=spokes), .004, .05, wr, .3), cap=(wheel, .02, .16, wr, .3),
                  tyre=(paint.Maker(car, "Wheel_FL", keep=rubber), .01, .05, wr, .3), rim=(paint.Maker(car, "Wheel_FL", drop=rubber | {k for k in spokes if not light.bright(np.array([k]))[0]}), .003, .06, wr, .3),
                  steer=(paint.Maker(car, "Steering_Wheel"), .004, .03, Rays(sv, st), .2), wiper=(paint.Maker(car, "Body", keep={"Wiper"}), .004, .02, solid, .1))
    colour, surface, clear = paint.paint(parts, makers, size)
    os.makedirs("/tmp/car", exist_ok=True)
    pickle.dump((parts, colour, surface, {k: (v[0].astype("f4"), v[1]) for k, v in clear.items()}), open(f"/tmp/car/{name}.parts.pkl", "wb"))
    finish(path, name)


def finish(path, name):
    """The last step alone, from what main kept in /tmp/car: quick to repeat."""
    car = Car(path)
    parts, colour, surface, clear = pickle.load(open(f"/tmp/car/{name}.parts.pkl", "rb"))
    # The cabin: nothing in the air, the maker's own colours.
    V, T, N, U = parts["int"]
    T = T[~tidy.in_the_air(car, V, T)]
    parts["int"] = V, T, N, U
    colour, surface, screen = tidy.cabin(car, parts["int"], colour, surface)
    levels = pack.build(car, name, parts, clear, colour)
    print(name, [(len(m["V"]), len(m["solid"]), len(m["glass"])) for m in levels])
    # Screens are lit with the front lamps.
    for m in levels[:2]:
        at = (m["U"][m["solid"]].mean(1) * len(screen)).astype(int).clip(0, len(screen) - 1)
        m["C"][m["solid"][screen[len(screen) - 1 - at[:, 1], at[:, 0]]], 1] = 255
    os.makedirs(OUT, exist_ok=True)
    numbers = pack.numbers(car, name, levels)
    lo, hi = levels[0]["V"].min(0), levels[0]["V"].max(0)
    levels = [pack.under(m, lo, hi) if i < 2 else m for i, m in enumerate(levels)]
    pack.write(f"{OUT}/{name}.bytes", levels, numbers, [0, .008, .03, .08])
    q = surface.copy()
    q[..., :2] = q[..., :2] * .5 + .5
    q[..., :2] = np.where(np.abs(q[..., :2] - .5) < .004, 128 / 255, q[..., :2])
    Image.fromarray(np.round(np.concatenate([paint.srgb(colour[..., :3]), colour[..., 3:]], 2).clip(0, 1) * 255).astype("u1")).save(f"{OUT}/{name}_color.png", optimize=True)
    Image.fromarray(np.round(q.clip(0, 1) * 255).astype("u1")).save(f"{OUT}/{name}_surface.png", optimize=True)
    pickle.dump((levels, colour, surface), open(f"{os.environ.get('CAR_OUT', '/tmp/car')}/{name}.game.pkl", "wb"))
    print("credit:", car.credit)


if __name__ == "__main__":
    (finish if sys.argv[3:] == ["finish"] else main)(sys.argv[1], sys.argv[2])
