"""Reads a motion capture file (BVH) and carries it over to our skeleton."""
import numpy as np, skeleton as sk
MX = np.diag([-1., 1, 1])           # the files face the same way as Unity but are mirrored
def read(path):
    J = []; stack = []; lines = open(path).read().split("\n"); i = 0; ch = 0
    while not lines[i].startswith("MOTION"):
        w = lines[i].split()
        if w and w[0] in ("ROOT", "JOINT"): J.append([w[1], stack[-1] if stack else -1, None, None, ch]); cur = len(J) - 1
        elif w and w[0] == "End": cur = -1
        elif w and w[0] == "{": stack.append(cur)
        elif w and w[0] == "}": stack.pop()
        elif w and w[0] == "OFFSET" and stack[-1] >= 0: J[stack[-1]][2] = np.array(list(map(float, w[1:4])))
        elif w and w[0] == "CHANNELS": J[stack[-1]][3] = w[2:]; J[stack[-1]][4] = ch; ch += int(w[1])
        i += 1
    n = int(lines[i + 1].split()[1]); dt = float(lines[i + 2].split()[2]); D = np.array([list(map(float, l.split())) for l in lines[i + 3:i + 3 + n]]); return J, dt, D
def rot(ax, deg):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a); R = np.zeros((len(a), 3, 3)); i, j = {"X": (1, 2), "Y": (2, 0), "Z": (0, 1)}[ax]; k = 3 - i - j
    R[:, k, k] = 1; R[:, i, i] = c; R[:, j, j] = c; R[:, i, j] = -s; R[:, j, i] = s; return R
def world(J, D):
    n = len(D); R = np.zeros((len(J), n, 3, 3)); P = np.zeros((len(J), n, 3))
    for k, (name, par, off, chans, c) in enumerate(J):
        r = np.broadcast_to(np.eye(3), (n, 3, 3)); t = np.broadcast_to(off, (n, 3)).copy()
        for m, h in enumerate(chans):
            if h.endswith("position"): t[:, "XYZ".index(h[0])] = D[:, c + m]
            else: r = r @ rot(h[0], D[:, c + m])
        if par < 0: R[k], P[k] = r, t
        else: R[k] = R[par] @ r; P[k] = P[par] + np.einsum("nij,nj->ni", R[par], t)
    return R, P
MAP = {"Hips": "Hips", "Spine": "LowerBack", "Chest": "Spine", "UpperChest": "Spine1", "Neck": "Neck1", "Head": "Head"}
for s, S in (("L", "Left"), ("R", "Right")):
    MAP.update({"Shoulder" + s: S + "Shoulder", "Arm" + s: S + "Arm", "ForeArm" + s: S + "ForeArm", "Hand" + s: S + "Hand", "Thigh" + s: S + "UpLeg", "Calf" + s: S + "Leg", "Foot" + s: S + "Foot", "Toe" + s: S + "ToeBase"})
NEXT = {"Arm": "ForeArm", "ForeArm": "Hand", "Thigh": "Calf", "Calf": "Foot"}
def swing(a, b):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b; K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + K + K @ K / (1 + c)
def carry(path, rest, fps=30):
    """-> turns of every bone (frames, bones, 3, 3) and places of the hips, at fps."""
    J, dt, D = read(path); D = D[1::max(1, round(1 / fps / dt))]; R, P = world(J, D); ix = {j[0]: k for k, j in enumerate(J)}; Z = np.zeros((1, D.shape[1])); R0, P0 = world(J, Z)
    leg = lambda pos, a, b, c: np.linalg.norm(pos(a) - pos(b)) + np.linalg.norm(pos(b) - pos(c)); src = lambda n: P0[ix[n], 0] @ MX; dst = lambda n: rest[sk.INDEX[n]]
    k = leg(dst, "ThighL", "CalfL", "FootL") / leg(src, "LeftUpLeg", "LeftLeg", "LeftFoot"); n = len(D); out = np.tile(np.eye(3), (n, len(sk.BONES), 1, 1))
    for b, (name, _, _) in enumerate(sk.BONES):
        if name in MAP:
            r = MX @ R[ix[MAP[name]]] @ MX; base = name[:-1]
            if name[-1] in "LR" and base in NEXT: c = NEXT[base] + name[-1]; r = r @ swing(dst(c) - dst(name), src(MAP[c]) - src(MAP[name]))
            out[:, b] = r
        elif sk.PARENT[b] >= 0: out[:, b] = out[:, sk.PARENT[b]]
    hips = P[ix["Hips"]] @ MX * k; return out, hips
