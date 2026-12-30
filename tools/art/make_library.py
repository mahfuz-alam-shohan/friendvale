"""Builds every house, shop, town building and street piece (near and far) into Art/Building/models.bytes.
Run after changing houses.py, civic.py or kit.py:  python3 tools/art/make_library.py"""
import os
import sys
from concurrent.futures import ProcessPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import civic
import houses
import service
from kit import save_library

ALL = houses.HOUSES + civic.SHOPS + civic.CIVIC + civic.PROPS + service.SERVICE
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Friendvale/Art/Building/models.bytes")


def one(i):
    near = houses.build(ALL[i], 64)
    far = houses.build(ALL[i], 24, 1)
    far.name = near.name + "#far"
    return near, far


if __name__ == "__main__":
    with ProcessPoolExecutor(4) as ex:
        pairs = list(ex.map(one, range(len(ALL))))
    models = [m for p in pairs for m in p]
    names = [m.name for m in models]
    assert len(set(names)) == len(names), "two models share a name"
    save_library(OUT, models)
    print(f"{len(pairs)} models, {os.path.getsize(OUT) / 1e6:.1f} MB")
    for a, b in pairs:
        lo, hi = a.size()
        print(f"  {a.name:16s} near {a.tris:5d}  far {b.tris:4d}  {hi[0] - lo[0]:5.1f} x {hi[2] - lo[2]:5.1f} m")
