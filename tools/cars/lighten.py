"""Fewer triangles for the same shape, keeping the lines between parts closed. Runs lighten.mjs."""
import json
import os
import subprocess
import tempfile
import numpy as np


def lighten(V, T, N, target, error=.004, weight=.02, prune=False, even=True):
    """V, T, N of one mesh; points doubled where parts meet. Returns the triangles that stay (they use the same points)."""
    with tempfile.TemporaryDirectory() as d:
        V.astype("f4").tofile(d + "/a.v")
        N.astype("f4").tofile(d + "/a.n")
        T.astype("u4").tofile(d + "/a.t")
        json.dump([dict(name="a", target=int(target), error=error, weight=weight, prune=prune, even=even)], open(d + "/jobs.json", "w"))
        subprocess.run(["node", os.path.join(os.path.dirname(os.path.abspath(__file__)), "lighten.mjs"), d], check=True)
        return np.fromfile(d + "/a.o", "u4").reshape(-1, 3).astype(int), float(open(d + "/a.e").read())
