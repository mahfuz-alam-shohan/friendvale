"""Motions: from the source files to the game's 33 bones. A motion is turns (frames, bones, 3, 3) in the world and places of the hips."""
import numpy as np, os, json, struct, source, cast, skeleton as sk, bvh
from parts import REF
MOCAP = os.environ.get("CMU_MOCAP", "/home/claude/una-dinosauria/cmu-mocap/data")
CACHE = os.environ.get("MOTION_CACHE", "/tmp/anim")       # made by read_motions.py
_rest = {}
def bones(g):
    if g not in _rest: b = source.load(REF[g])["bones"]; _rest[g] = (sk.rest(b), {x[0]: np.array(x[2])[:3, :3] / np.linalg.norm(np.array(x[2])[:3, :3], axis=0) for x in b})
    return _rest[g]
def closest_turn(M): u, _, vt = np.linalg.svd(M); d = np.sign(np.linalg.det(u @ vt)); u = u.copy(); u[..., :, 2] *= d[..., None]; return u @ vt
def captured(name, g):
    """One of the library's own motions."""
    a = np.load(f"{CACHE}/{name}.npz"); nm = a["names"].tolist(); G = a["G"].astype(float); rest, R0 = bones(g); n = len(G); out = np.zeros((n, len(sk.BONES), 3, 3))
    for i in range(len(sk.BONES)):
        r = 0
        for b in sk.members(i): m = G[:, nm.index(b), :3, :3]; m = m / np.linalg.norm(m, axis=1, keepdims=True); r = r + m @ R0[b].T
        out[:, i] = sk.AXES @ closest_turn(r) @ sk.AXES.T
    return out, sk.unity(G[:, nm.index("Bip01 Pelvis"), :3, 3])
def places(R, hips, g):
    rest = bones(g)[0]; P = np.zeros((len(R), len(sk.BONES), 3)); P[:, 0] = hips
    for i in range(1, len(sk.BONES)): p = sk.PARENT[i]; P[:, i] = P[:, p] + np.einsum("nij,j->ni", R[:, p], rest[i] - rest[p])
    return P
def matrices(R, hips, g):
    """What the skin needs: rest pose -> pose, for every frame."""
    rest = bones(g)[0]; P = places(R, hips, g); M = np.zeros((*R.shape[:2], 4, 4)); M[..., :3, :3] = R; M[..., :3, 3] = P - np.einsum("fnij,nj->fni", R, rest); M[..., 3, 3] = 1; return M
