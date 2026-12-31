"""Builds the insides of garage, car wash and petrol station, and the machines that move or stand outside, into Art/Places/Resources/Places.
Run after changing places.py, service.py or machines.py:  python3 tools/art/make_places.py
A file: "FVP1", pieces (name, corners, triangles), then boxes one can't walk through. A corner is 32 bytes: place, direction, colour and lamplight,
picture place, surface and daylight. Code/Runtime/Places/PlaceFile.cs reads it."""
import os
import struct
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import places as I

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Friendvale/Art/Places/Resources/Places")
FILES = {
    "garage": [("room", I.garage_in, 96, True), ("lift_arms", I.lift_arms, 32, False)],
    "carwash": [("room", I.carwash_in, 96, True), ("gantry", I.wash_gantry, 32, False), ("brush_side", I.brush_side, 24, False), ("brush_top", I.brush_top, 24, False)],
    "petrol": [("room", I.petrol_in, 96, True)],
    "petrol_out": [("pump", I.pump, 48, False), ("pump_hose", I.pump_hose, 24, False), ("nozzle", I.nozzle, 24, False), ("charger", I.charger, 48, False), ("plug", I.plug, 24, False), ("can", I.can, 32, False)],
    "carwash_out": [("washer", I.washer, 48, False), ("lance", I.lance, 32, False)],
}


def piece(job):
    file, name, fn, rays, room = job
    m = I.make(getattr(I, fn), rays, room)
    return file, name, np.array(m.v), np.array(m.n), np.array(m.uv), np.array(m.la), np.array(m.co), np.array(m.li), np.array(m.t), getattr(m, "solids", [])


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    want = sys.argv[1:] or list(FILES)
    jobs = [(f, n, fn.__name__, r, room) for f in want for n, fn, r, room in FILES[f]]
    with ProcessPoolExecutor(4) as ex:
        done = list(ex.map(piece, jobs))
    for f in want:
        body, solids, count = b"", [], 0
        for _, name, v, n, uv, la, co, li, t, so in (d for d in done if d[0] == f):
            c = np.zeros(len(v), np.dtype([("v", "<f4", 3), ("n", "i1", 4), ("c", "u1", 4), ("u", "<f4", 2), ("k", "u1", 4)]))
            c["v"] = v
            c["n"][:, :3] = np.round(np.clip(n, -1, 1) * 127)
            b = lambda x: np.round(np.clip(x, 0, 1) * 255)
            c["c"][:, :3] = b(co[:, 1:4]); c["c"][:, 3] = b(li)
            c["u"] = uv
            c["k"][:, 0] = la; c["k"][:, 1] = b(co[:, 0])
            assert len(v) < 65536, name
            body += struct.pack("<i", len(name)) + name.encode() + struct.pack("<ii", len(v), len(t)) + c.tobytes() + t.astype("<u2").tobytes() + (b"\0\0" if len(t) % 2 else b"")
            solids += so; count += 1
            print(f"{f:12s} {name:12s} {len(t) // 3:6d} triangles {len(v):6d} corners")
        with open(f"{OUT}/{f}.bytes", "wb") as fh:
            fh.write(b"FVP1" + struct.pack("<i", count) + body + struct.pack("<i", len(solids)) + np.array(solids, "<f4").tobytes())
