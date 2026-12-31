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

# ---------- the game's motions ----------
I = sk.INDEX
FINGERS = [I[n + s] for s in "LR" for n in ("Thumb", "Fingers", "Tips")]
SPEEDS = {"m": ["m_walk_slow_02", "m_walk_neutral", "m_walk_fast_02", "m_run_slow_01", "m_run_neutral", "m_run_fast_02"],
          "f": ["f_walk_slow_02", "f_walk_neutral", "f_walk_fast_02", "f_run_slow_01", "f_run_neutral", "f_run_fast_01"]}
NAMES = ["walk_slow", "walk", "walk_fast", "jog", "run", "sprint"]
STEPS = 48                      # samples in one stride
def yaw_of(R):                  # which way the hips face
    f = R[:, 0] @ np.array([0, 0, 1.]); return np.unwrap(np.arctan2(f[:, 0], f[:, 2]))
def turn_y(a): c, s = np.cos(a), np.sin(a); z, o = np.zeros_like(c), np.ones_like(c); return np.stack([np.stack([c, z, s], -1), np.stack([z, o, z], -1), np.stack([-s, z, c], -1)], -2)
def to_quat(R):
    m = R; t = np.einsum("...ii", m); q = np.stack([m[..., 2, 1] - m[..., 1, 2], m[..., 0, 2] - m[..., 2, 0], m[..., 1, 0] - m[..., 0, 1], 1 + t], -1)
    for k, (a, b, c) in enumerate(((0, 1, 2), (1, 2, 0), (2, 0, 1))):
        big = 1 + m[..., a, a] - m[..., b, b] - m[..., c, c]; alt = np.zeros_like(q); alt[..., a] = big; alt[..., b] = m[..., b, a] + m[..., a, b]; alt[..., c] = m[..., a, c] + m[..., c, a]; alt[..., 3] = m[..., c, b] - m[..., b, c]
        use = (t < 0) & (m[..., a, a] >= m[..., b, b]) & (m[..., a, a] >= m[..., c, c]); q = np.where(use[..., None], alt, q)
    return q / np.linalg.norm(q, axis=-1, keepdims=True)
def from_quat(q):
    x, y, z, w = np.moveaxis(q, -1, 0); return np.stack([np.stack([1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], -1), np.stack([2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], -1), np.stack([2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)], -1)], -2)
def sample(A, t, wrap=False):
    n = len(A); t = np.asarray(t, float); i = np.floor(t).astype(int); f = t - i; j = i + 1
    if wrap: i, j = i % (n - 1), j % (n - 1)                       # first and last frame are the same
    else: i, j = np.clip(i, 0, n - 1), np.clip(j, 0, n - 1)
    f = f.reshape(-1, *[1] * (A.ndim - 1)); return A[i] * (1 - f) + A[j] * f
def sample_turns(R, t, wrap=False): return closest_turn(sample(R, t, wrap))
def feet_down(R, hips, g, wrap, fps):
    """Which foot stands still on the ground at each frame."""
    P = places(R, hips, g); out = []
    for s in "LR":
        toe, heel = P[:, I["Toe" + s]], P[:, I["Foot" + s]]; step = (hips[-1] - hips[0]) * [1, 0, 1]
        def speed(p):
            q = np.concatenate([p[-2:-1] - step, p, p[1:2] + step]) if wrap else np.concatenate([p[:1], p, p[-1:]]); return np.linalg.norm(q[2:] - q[:-2], axis=1) * fps / 2
        v = np.minimum(speed(toe), speed(heel)); travel = np.linalg.norm(step) / max(1, len(R) - 1) * fps; d = (v < .30 + .18 * travel) & (toe[:, 1] < np.percentile(toe[:, 1], 5) + .045)
        for _ in range(1): d = (np.roll(d, 1) & np.roll(d, -1)) | d if wrap else d
        out.append(d)
    return np.stack(out, 1)
class Motion: pass
def finish(name, R, hips, root, yaw, fps, down, loop, travel=0., marks=None):
    """R in the world; root (x, z) and yaw per frame are what carries the person along. The rest is the pose on the spot."""
    n = len(R); m = Motion(); Y = turn_y(-np.asarray(yaw, float)); L = np.zeros_like(R)
    for i in range(len(sk.BONES)): p = sk.PARENT[i]; L[:, i] = Y @ R[:, i] if p < 0 else np.swapaxes(R[:, p], 1, 2) @ R[:, i]
    h = hips - np.stack([root[:, 0], np.zeros(n), root[:, 1]], 1); m.hips = np.einsum("nij,nj->ni", Y, h); m.q = to_quat(L)
    for i in range(1, n): f = (m.q[i] * m.q[i - 1]).sum(-1) < 0; m.q[i][f] *= -1
    m.name, m.fps, m.down, m.loop, m.travel = name, fps, down, loop, travel; m.root = np.c_[root, yaw]; m.marks = marks or {}; return m
def relaxed(g):
    R, _ = captured(f"{g}_walk_neutral", g); q = np.stack([closest_turn((np.swapaxes(R[:, sk.PARENT[i]], 1, 2) @ R[:, i]).mean(0)) for i in FINGERS]); return q
def loose_fist(g, open_hand):
    """Runners' hands: half closed, and the same through the whole run, so fingers never twitch."""
    R, _ = captured(SPEEDS[g][4], g); f = np.stack([closest_turn((np.swapaxes(R[:, sk.PARENT[i]], 1, 2) @ R[:, i]).mean(0)) for i in FINGERS]); a, b = to_quat(open_hand), to_quat(f); b *= np.sign((a * b).sum(1, keepdims=True)); q = a * .4 + b * .6; return from_quat(q / np.linalg.norm(q, axis=1, keepdims=True))
def set_fingers(R, q):
    for i, r in zip(FINGERS, q): R[:, i] = R[:, sk.PARENT[i]] @ r
def stride(src, name, g, hands):
    """A loop of two steps, laid out so that the left foot reaches furthest forward at 0 and the right at the half."""
    return stride_of(*captured(src, g), name, g, hands)
def stride_of(R, h, name, g, hands):
    n = len(R) - 1; P = places(R, h, g); step = h[-1] - h[0]; T = n / 30
    if hands is not None: set_fingers(R, hands)
    fw = [P[:-1, I["Foot" + s], 2] - h[:-1, 2] for s in "LR"]; fine = np.linspace(0, n, n * 20, endpoint=False)
    def top(a): v = np.interp(fine, np.arange(n + 1), np.r_[a, a[:1]]); v = np.convolve(np.r_[v[-20:], v, v[:20]], np.ones(41) / 41, "valid"); return fine[np.argmax(v)]
    l, r = top(fw[0]), top(fw[1]); r = r if r > l else r + n; ph = np.arange(STEPS) / STEPS
    t = np.where(ph < .5, l + (r - l) * ph * 2, r + (l + n - r) * (ph - .5) * 2); t = np.r_[t, t[0] + n]; k = np.floor(t / n); tt = t - k * n
    Rn = sample_turns(R, tt, True); hh = sample(np.concatenate([h[:-1], h[-1:]]) - np.outer(np.arange(n + 1) / n, step), np.minimum(tt, n)); d = np.linalg.norm(step); world_h = hh + np.outer(t / n, step)
    world_h[-1] = world_h[0] + step; down = feet_down(Rn, world_h, g, True, STEPS / T); x0 = hh[:, 0].mean(); z = np.linspace(world_h[0, 2], world_h[0, 2] + d, STEPS + 1); z += (world_h[:, 2] - z).mean()
    return finish(name, Rn, world_h, np.c_[np.full(STEPS + 1, x0), z], np.zeros(STEPS + 1), STEPS / T, down, True, d / T)
def clip(path, g): return bvh.carry(f"{MOCAP}/{path}.bvh", bones(g)[0])
def face(R, h, yaw, at):
    """Turns a recording so that `yaw` becomes straight ahead, and starts it on the spot."""
    T = turn_y(np.array([-yaw]))[0]; h = (h - np.asarray(at) * [1, 0, 1]) @ T.T; return T @ R, h
def locals_of(R): L = R.copy(); p = sk.PARENT; L[:, 1:] = np.stack([np.swapaxes(R[:, p[i]], 1, 2) @ R[:, i] for i in range(1, len(sk.BONES))], 1); return L
def compose(L):
    R = L.copy()
    for i in range(1, len(sk.BONES)): R[:, i] = R[:, sk.PARENT[i]] @ L[:, i]
    return R
def one_loop(R, h, lo, hi, shortest, longest):
    """Finds the stretch that ends most like it began, and closes the small gap over its whole length."""
    a = np.array([h[hi] - h[lo]])[0]; R, h = face(R, h, np.arctan2(a[0], a[2]), h[lo]); L = locals_of(R); D = L[:, [i for i in range(len(sk.BONES)) if i not in FINGERS]]; V = np.gradient(D, axis=0); best = None
    for i in range(lo, hi - shortest):
        for j in range(i + shortest, min(hi, i + longest) + 1):
            e = np.abs(D[i] - D[j]).mean() + 2 * np.abs(V[i] - V[j]).mean() + 2 * abs(h[i, 1] - h[j, 1])
            if best is None or e < best[0]: best = (e, i, j)
    _, i, j = best; n = j - i; L, h = L[i:j + 1], h[i:j + 1].copy(); q = to_quat(L); w = np.linspace(-.5, .5, n + 1); gap = to_quat(np.swapaxes(L[0], 1, 2)[None] @ L[-1][None])[0]; gap *= np.sign(gap[:, 3:]); out = L.copy()
    for k in range(n + 1):     # both ends move half the gap towards each other
        g2 = gap * np.r_[1, 1, 1, 0] * -w[k]; g2[:, 3] = 1; out[k] = L[k] @ from_quat(g2 / np.linalg.norm(g2, axis=1, keepdims=True))
    h[:, 1] -= w * (h[-1, 1] - h[0, 1]); h -= [h[0, 0], 0, h[0, 2]]; return compose(out), h, best
def settle(R, h, g, on=.012):
    """Puts the lowest toe of a recording on the ground."""
    P = places(R, h, g); t = np.minimum(P[:, I["ToeL"], 1], P[:, I["ToeR"], 1]); return h - [0, np.percentile(t, 10) - on, 0]
def crouched(g, hands):
    R, h = clip("136/136_09", g); R, h, best = one_loop(R, h, 90, 262, 28, 60); set_fingers(R, hands); return stride_of(R, settle(R, h, g), "crouch_walk", g, None)
def crouch_still(g, hands):
    """The quiet crouch before that walk; the breathing comes from standing still."""
    R, h = clip("136/136_10", g); R, h = R[4:24], h[4:24]; R, h = face(R, h, yaw_of(R).mean(), h.mean(0)); set_fingers(R, hands); b, _ = captured(f"{g}_idle_neutral_01", g); t = np.linspace(0, len(b) - 1, int((len(b) - 1) / 2) + 1); L = locals_of(sample_turns(b, t)); m = closest_turn(L.mean(0)); out = np.repeat(closest_turn(locals_of(R).mean(0))[None], len(t), 0)
    for i in range(1, len(sk.BONES)): out[:, i] = out[:, i] @ np.swapaxes(m[i], 0, 1) @ L[:, i]
    out = compose(out); hh = np.repeat(h.mean(0)[None], len(t), 0); hh[:, [0, 2]] = 0; return finish("crouch", out, settle(out, hh, g), np.zeros((len(t), 2)), np.zeros(len(t)), 15, np.ones((len(t), 2), bool), True)
def balancing(g, hands):
    """Arms out and swaying, as on a beam. Only the upper body is used."""
    R, h = clip("089/89_06", g); R, h, best = one_loop(R, h, 560, 900, 60, 200); set_fingers(R, hands); n = len(R); return finish("balance", R, h, np.c_[h[:, 0], h[:, 2]], np.zeros(n), 30, np.ones((n, 2), bool), True)
def carried(name, R, h, g, hands, lift=None, marks=None, down=None):
    """A one-off move that takes the body along: root along the ground from the hips, height from `lift`."""
    set_fingers(R, hands); n = len(R); root = smooth(h[:, [0, 2]], 7); root -= root[0]; h = h - np.r_[h[0, 0], 0, h[0, 2]]; lift = np.zeros(n) if lift is None else lift; h = h - np.c_[np.zeros(n), lift, np.zeros(n)]
    m = finish(name, R, h, root, np.zeros(n), 30, np.zeros((n, 2), bool) if down is None else down, False, marks=marks); m.lift = lift; return m
def roll(g, hands):
    R, h = clip("127/127_23", g); a, b = 8, 62; R, h = R[a:b], h[a:b]; d = h[-1] - h[0]; R, h = face(R, h, np.arctan2(d[0], d[2]), h[0]); return carried("roll", R, settle(R, h, g), g, hands)
def land_hard(g, hands):
    R, h = clip("082/82_02", g); a, b = 308, 372; R, h = R[a:b], h[a:b]; R, h = face(R, h, yaw_of(R)[:20].mean(), h[0]); P = places(R, h, g); toe = np.minimum(P[:, I["ToeL"], 1], P[:, I["ToeR"], 1]); k = int(np.argmax(toe < np.percentile(toe, 10) + .04)); h = settle(R, h, g); fall = np.zeros(len(R)); fall[:k] = (toe[:k] - np.percentile(toe, 10)); h[:, 1] -= fall; return carried("land_hard", R, h, g, hands, marks=dict(land=k), down=np.repeat((np.arange(len(R)) >= k)[:, None], 2, 1))
def ladder(g, hands):
    """How the back is held on a ladder: straight up and down, a little towards it, swaying gently from step to step. Hands and feet are put on the rungs by the game."""
    n = 25; t = np.arange(n) / (n - 1) * 2 * np.pi; L = np.repeat(np.eye(3)[None, None], n, 0).repeat(len(sk.BONES), 1)
    def turn(ax, deg): return bvh.rot(ax, np.broadcast_to(np.asarray(deg, float), (n,)))
    L[:, I["Hips"]] = turn("Z", 2.5 * np.cos(t)) @ turn("X", 7); L[:, I["Spine"]] = turn("Z", -2 * np.cos(t)) @ turn("X", 3); L[:, I["Chest"]] = turn("Y", 5 * np.cos(t)) @ turn("X", 2); L[:, I["Neck"]] = turn("X", -9); L[:, I["Head"]] = turn("Y", -4 * np.cos(t)) @ turn("X", -8)
    for k, q in zip(FINGERS, hands): L[:, k] = q
    down = turn("Z", 70), turn("Z", -70)
    for x, d in zip("LR", down): L[:, I["Arm" + x]] = d
    hh = np.c_[.012 * np.cos(t), np.full(n, .90 if g == "m" else .92), np.zeros(n)]; return finish("ladder", compose(L), hh, np.zeros((n, 2)), np.zeros(n), 24, np.zeros((n, 2), bool), True)
def climb(g, hands):
    """Climbing backwards off a ledge, played the other way round: hands on top, a foot up, and up."""
    R, h = clip("081/81_14", g); a, b = 402, 497; R, h = R[a:b][::-1].copy(), h[a:b][::-1].copy(); R, h = face(R, h, yaw_of(R)[:60].mean(), h[0]); P = places(R, h, g); t = np.minimum(P[:15, I["ToeL"], 1], P[:15, I["ToeR"], 1]); h = h - [0, np.median(t) - .012, 0]; P = places(R, h, g); n = len(R)
    feet = np.maximum(P[:, I["ToeL"], 1], P[:, I["ToeR"], 1]); top = np.median(feet[-8:]); lift = np.clip(smooth(np.maximum.accumulate(P[:, 0, 1] - P[0, 0, 1])[:, None], 9)[:, 0], 0, None); hips = h[:, 1]; s = np.clip((hips - hips.min()) / (hips[-1] - hips.min()), 0, 1); s[:int(np.argmin(hips))] = 0; s = np.maximum.accumulate(s); lift = smooth(s[:, None], 9)[:, 0]; lift = (lift - lift[0]) / (lift[-1] - lift[0]) * (top - .012)
    hand = [P[:, I["Fingers" + x], :] for x in "LR"]; on = np.where(hips < hips[0] - .12)[0]; low = int(np.argmin(hips)); edge = P[low, [I["ToeL"], I["ToeR"]], 2].max() + .09; print("   climb: top %.2f, hands on from %d of %d, edge %.2f" % (top, on[0], n, edge))
    return carried("climb", R, h, g, hands, lift=lift, marks=dict(off=int(on[0]), land=n - 1, top=float(top - .012), edge=float(edge)))
def turn_z(a): c, s = np.cos(a), np.sin(a); z, o = np.zeros_like(c), np.ones_like(c); return np.stack([np.stack([c, -s, z], -1), np.stack([s, c, z], -1), np.stack([z, z, o], -1)], -2)
def upright(R, h, g, sway=.55, most=np.radians(50), planted=False):
    """Takes the lean out of a standing pose: level hips and shoulders, back and head straight up on average, a little less sway, and no looking further round than is natural. The feet stay where they are."""
    P = places(R, h, g); P0 = P
    if planted:                                                             # small steps in the recording would ask for steps in the game: both feet stay where they start
        P = P.copy(); R = R.copy()
        for x in "LR":
            for b in ("Foot", "Toe"): P[:, I[b + x]] = P[0, I[b + x]]; R[:, I[b + x]] = R[0, I[b + x]]
    R0 = R; R = R.copy(); h = h.copy(); head = R0[:, I["Head"]] @ np.array([0, 0, 1.]); y = np.unwrap(np.arctan2(head[:, 0], head[:, 2])); calm = min(1., most / np.abs(y - np.median(y)).max()); fix = {}
    for b in ("Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"):
        A = R0[:, I[b]]; f = A[:, :, 2]; yaw = np.unwrap(np.arctan2(f[:, 0], f[:, 2])); mid = np.median(yaw); T = turn_y((yaw - mid) * calm - yaw); A = T @ A
        Y = turn_y((yaw - mid) * calm); D = np.einsum("nji,njk->nik", Y, A); side = np.arctan2(D[:, 1, 0], D[:, 0, 0]) if b in ("Hips", "UpperChest") else np.arctan2(-D[:, 0, 1], D[:, 1, 1])
        if b == "UpperChest": u = P[:, I["ArmR"]] - P[:, I["ArmL"]]; side = np.arctan2(u[:, 1], np.hypot(u[:, 0], u[:, 2]))
        lim = np.radians(6 if b == "Head" else 2.6 if b == "Hips" and planted else 3)
        fix[b] = Y @ turn_z(lim * np.tanh((side - side.mean()) * sway / lim) - side) @ np.swapaxes(Y, 1, 2) @ T
    for i, n in enumerate(sk.NAMES):
        if any(k in n for k in ("Thigh", "Calf", "Foot", "Toe")): continue
        b = n if n in fix else "Head" if n in ("Jaw", "EyeL", "EyeR", "LidL", "LidR") else "UpperChest"; R[:, i] = fix[b] @ R0[:, i]
    rest = bones(g)[0]; N = places(R, h, g)[:, I["Neck"]]; h[:, 0] += (P[:, I["FootL"], 0] + P[:, I["FootR"], 0]).mean() / 2 - N[:, 0].mean()
    if planted: off = (places(R, h, g)[:, I["Neck"]] - (P[:, I["FootL"]] + P[:, I["FootR"]]) / 2)[:, [0, 2]]; far = np.linalg.norm(off, axis=1); h[:, [0, 2]] += off * (np.tanh(far / .075) * .075 / np.maximum(far, 1e-6) - 1)[:, None]      # weight on one leg, never leaning over
    if planted:                                                             # and low enough for both legs to reach the ground
        for x in "LR": t, c, a = I["Thigh" + x], I["Calf" + x], I["Foot" + x]; v = P[:, a] - h - np.einsum("nij,j->ni", R[:, 0], rest[t] - rest[0]); most = np.linalg.norm(rest[c] - rest[t]) + np.linalg.norm(rest[a] - rest[c]) - .004; h[:, 1] -= np.maximum(0, -v[:, 1] - np.sqrt(most ** 2 - v[:, 0] ** 2 - v[:, 2] ** 2))
    for x in "LR":                                                         # legs reach from the levelled hips to the same ankles
        t, c, a = I["Thigh" + x], I["Calf" + x], I["Foot" + x]; top = h + np.einsum("nij,j->ni", R[:, 0], rest[t] - rest[0]); la, lb = np.linalg.norm(rest[c] - rest[t]), np.linalg.norm(rest[a] - rest[c]); v = P[:, a] - top; d = np.linalg.norm(v, axis=1); e = np.minimum(d, la + lb - .002); v = v / d[:, None]
        side = P[:, c] - P[:, t]; side = side - (side * v).sum(1, keepdims=True) * v; w = R0[:, a] @ np.array([0, 0, 1.]); w = w - (w * v).sum(1, keepdims=True) * v; side = side + w * .02; side /= np.linalg.norm(side, axis=1, keepdims=True); k = (la * la + e * e - lb * lb) / (2 * e); knee = top + v * k[:, None] + side * np.sqrt(np.maximum(la * la - k * k, 0))[:, None]; end = top + v * e[:, None]
        for b, u0, u1 in ((t, P[:, c] - P[:, t], knee - top), (c, P0[:, a] - P0[:, c], end - knee)): R[:, b] = between(u0, u1) @ R0[:, b]
    return R, h
def between(a, b):
    a = a / np.linalg.norm(a, axis=1, keepdims=True); b = b / np.linalg.norm(b, axis=1, keepdims=True); v = np.cross(a, b); c = (a * b).sum(1); K = np.zeros((len(a), 3, 3)); K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -v[:, 2], v[:, 1], v[:, 2], -v[:, 0], -v[:, 1], v[:, 0]; return np.eye(3) + K + K @ K / (1 + c)[:, None, None]
def lean(R, h, g, over=.042, roll=4.5):
    """Standing at ease: the weight over the right leg, that hip out and up, the other knee soft and its foot a little ahead and out. Nobody stands square."""
    R0 = R; R = R.copy(); h = h.copy(); n = len(R); P0 = places(R0, h, g); rest = bones(g)[0]; o = np.ones(n); fix = {"Hips": roll, "Spine": roll * .3, "Chest": -roll * .4, "UpperChest": -roll * .55, "Neck": -roll * .2, "Head": 1.2}
    for i, b in enumerate(sk.NAMES):
        if any(k in b for k in ("Thigh", "Calf", "Foot", "Toe")): continue
        k = b if b in fix else "Head" if b in ("Jaw", "EyeL", "EyeR", "LidL", "LidR") else "UpperChest"; R[:, i] = turn_z(np.radians(fix[k]) * o) @ R0[:, i]
    h[:, 0] += over
    to = {x: P0[:, I["Foot" + x]].copy() for x in "LR"}; to["L"] += [-.025, 0, .075]; Y = turn_y(np.radians(-11) * o)
    for b in ("FootL", "ToeL"): R[:, I[b]] = Y @ R0[:, I[b]]
    for x in "LR":                                                         # low enough for both legs to reach
        t, c, a = I["Thigh" + x], I["Calf" + x], I["Foot" + x]; most = np.linalg.norm(rest[c] - rest[t]) + np.linalg.norm(rest[a] - rest[c]) - (.0015 if x == "R" else .006); v = to[x] - h - np.einsum("nij,j->ni", R[:, 0], rest[t] - rest[0]); h[:, 1] -= np.maximum(0, -v[:, 1] - np.sqrt(most ** 2 - v[:, 0] ** 2 - v[:, 2] ** 2))
    for x in "LR":
        t, c, a = I["Thigh" + x], I["Calf" + x], I["Foot" + x]; top = h + np.einsum("nij,j->ni", R[:, 0], rest[t] - rest[0]); la, lb = np.linalg.norm(rest[c] - rest[t]), np.linalg.norm(rest[a] - rest[c]); v = to[x] - top; d = np.linalg.norm(v, axis=1); e = np.minimum(d, la + lb - .001); v = v / d[:, None]
        w = R[:, a] @ np.array([0, 0, 1.]); w = w - (w * v).sum(1, keepdims=True) * v; w /= np.linalg.norm(w, axis=1, keepdims=True); k = (la * la + e * e - lb * lb) / (2 * e); knee = top + v * k[:, None] + w * np.sqrt(np.maximum(la * la - k * k, 0))[:, None]; end = top + v * e[:, None]; T = Y if x == "L" else np.eye(3)[None]
        for b, u0, u1 in ((t, P0[:, c] - P0[:, t], knee - top), (c, P0[:, a] - P0[:, c], end - knee)): u0 = np.einsum("nij,nj->ni", np.broadcast_to(T, (n, 3, 3)), u0); R[:, b] = between(u0, u1) @ T @ R0[:, b]
    return R, h
STANDING = {   # what people do while they stand about: name, recording, from and to (seconds), how much of the recorded sway is kept
    "m": (("idle_weight", "gestic_listen_relaxed_01", 2, 25, 1.), ("idle_hips", "idle_waiting_01", 9.5, 28, 1.), ("idle_arms", "idle_neutral_08", 19.5, 29, 1.), ("idle_wrist", "idle_neutral_07", 5, 12.5, 1.), ("idle_face", "idle_touch_face_01", 0, 99, 1.), ("idle_scratch", "idle_scratch_head_01", 0, 99, 1.)),
    "f": (("idle_weight", "idle_neutral_08", 1.5, 22, 1.), ("idle_hips", "idle_waiting_01", 15.5, 34, 1.), ("idle_hip", "idle_neutral_09", 0, 99, 1.), ("idle_think", "gestic_thoughtful_01", 0, 99, 1.), ("idle_face", "idle_touch_face_01", 0, 99, 1.), ("idle_hair", "idle_touch_hair_01", 0, 99, 1.))}
PLAIN = (("idle", "idle_neutral_01"), ("idle_look", "idle_look_around_01"), ("idle_breathe", "idle_breathe_01"), ("idle_shift", "idle_neutral_03"))      # the stance everybody comes back to
HANGING = ("idle_weight", "idle_hips")      # hands hang loose; everywhere else the recorded fingers do what the arms are there for
_wardrobe = []
def still(src, name, g, hands, fps=15, lo=0, hi=1e9, sway=.55):
    R, h = captured(src, g)
    if sway != 1. or name in HANGING: set_fingers(R, hands)
    t = np.linspace(0, len(R) - 1, int(round((len(R) - 1) / 30 * fps)) + 1); R0, h0 = sample_turns(R, t), sample(h, t); R, h = upright(R0, h0, g, sway, planted=sway == 1.)
    plain = name in dict(PLAIN)
    if plain or sway == 1.: R, h = lean(R, h, g, *(() if plain else (.012, 1.2))); R0, h0 = R, h      # the feet stay where they are from one move to the next
    if sway == 1. or plain:
        import arms, dressed
        if not _wardrobe: _wardrobe.append(dressed.Wardrobe(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../..")))
        print("  ", g, name); R = arms.settle(R, h, R0, h0, g, _wardrobe[0], fps, places, between)
    s = slice(int(lo * fps), int(min(hi * fps, len(R))) + 1); R, h = R[s], h[s]; return finish(name, R, h, np.zeros((len(R), 2)), np.zeros(len(R)), fps, np.ones((len(R), 2), bool), True)
def smooth(a, n):
    if n < 2: return a
    k = np.hanning(n + 2)[1:-1]; k /= k.sum(); p = n // 2; b = np.concatenate([np.repeat(a[:1], p, 0), a, np.repeat(a[-1:], n - 1 - p, 0)]); return np.stack([np.convolve(b[:, i], k, "valid") for i in range(a.shape[1])], 1)
def turning(src, name, g, hands):
    R, h = captured(src, g); set_fingers(R, hands); y = yaw_of(R); y = y - y[0]; n = len(R); want = np.radians({"60": 60, "90": 90, "120": 120, "180": 180}[src.split("_")[-1]]) * (-1 if "left" in src else 1)
    y = smooth(y[:, None], 9)[:, 0]; y = y * (want / y[-1]) if abs(y[-1]) > .1 else y; act = np.where(np.abs(np.gradient(y)) > .004)[0]; a, b = max(0, act[0] - 4), min(n - 1, act[-1] + 8)
    return finish(name, R[a:b + 1], h[a:b + 1], np.zeros((b - a + 1, 2)), y[a:b + 1] - y[a], 30, feet_down(R, h, g, False, 30)[a:b + 1], False)
def sitting(src, name, g, hands, end):
    """The root stays where the person stands (end = False) or stood up from (end = True)."""
    R, h = captured(src, g); set_fingers(R, hands); d = feet_down(R, h, g, False, 30); v = np.linalg.norm(np.gradient(h, axis=0), axis=1) * 30; act = np.where(v > .03)[0]; a, b = max(0, act[0] - 3), min(len(R) - 1, act[-1] + 6)
    base = h[-1] if end else h[0]; return finish(name, R[a:b + 1], h[a:b + 1], np.tile([base[0], base[2]], (b - a + 1, 1)), np.zeros(b - a + 1), 30, d[a:b + 1], False)
def seated(src, name, g, hands, stand):
    R, h = captured(src, g); set_fingers(R, hands); t = np.linspace(0, len(R) - 1, int(round((len(R) - 1) / 2)) + 1); R, h = sample_turns(R, t), sample(h, t); h = h - h[0] + stand; return finish(name, R, h, np.zeros((len(R), 2)), np.zeros(len(R)), 15, np.ones((len(R), 2), bool), True)
def jump(path, name, g, a, off, land, b, hands, facing=0.):
    """a: start of the crouch, off: toes leave, land: toes touch, b: standing again."""
    R, h = bvh.carry(f"{MOCAP}/{path}.bvh", bones(g)[0]); set_fingers(R, hands); y0 = np.median(yaw_of(R)[off - 2:land]); T = turn_y(np.array([-y0]))[0]; R = T @ R; h = h @ T.T
    P = places(R, h, g); toe = np.minimum(P[:, I["ToeL"], 1], P[:, I["ToeR"], 1]); h = h - [0, np.percentile(toe[a:b], 8) - .012, 0]
    root = h[:, [0, 2]].copy(); up = np.zeros(len(R)); k = np.arange(len(R)); air = (k >= off) & (k <= land); x = (k - off) / (land - off); peak = max(.12, (P[off:land + 1, I["Hips"], 1]).max() - max(P[off, 0, 1], P[land, 0, 1])); up[air] = 4 * peak * (x * (1 - x))[air]
    root = smooth(root, 5); h = h - np.c_[np.zeros(len(R)), up, np.zeros(len(R))]; d = np.repeat(~air[:, None], 2, 1); s = slice(a, b + 1)
    return finish(name, R[s], h[s], root[s], np.zeros(b - a + 1), 30, d[s], False, marks=dict(off=off - a, land=land - a, apex=a * 0 + int(off + np.argmax(up[off:land + 1])) - a))
def standing(g): hands = relaxed(g); return [still(f"{g}_{src}", name, g, hands) for name, src in PLAIN] + [still(f"{g}_{src}", name, g, hands, 15, lo, hi, sway) for name, src, lo, hi, sway in STANDING[g]]
def everything(g):
    hands = relaxed(g); fists = loose_fist(g, hands); out = [stride(s, n, g, hands if "walk" in s else fists) for s, n in zip(SPEEDS[g], NAMES)]
    for side in ("left", "right"): out += [turning(f"{g}_turn_{side}_{d}", f"turn_{side}_{d}", g, hands) for d in ("90", "180")]
    down = sitting(f"{g}_sit_down_chair_01", "sit_down", g, hands, False); out += [down, seated(f"{g}_sit_chair_idle_neutral_01", "sit", g, hands, down.hips[-1]), sitting(f"{g}_sit_stand_up_chair_01", "stand_up", g, hands, True)]
    out += [crouched(g, hands), crouch_still(g, hands), balancing(g, hands), roll(g, hands), land_hard(g, hands), climb(g, hands), ladder(g, hands)]
    out += [jump("013/13_39", "jump", g, 30, 41, 56, 76, hands), jump("075/75_03", "leap", g, 14, 23, 30, 40, hands)]
    return out + standing(g)
def kept(path, but):
    """The movements already in a file, as they are, without the named ones."""
    d = open(path, "rb").read(); n = struct.unpack("<I", d[4:8])[0]; head = json.loads(d[8:8 + n])["motions"]; ends = [m["at"] for m in head[1:]] + [len(d) - 8 - n]; return [(m, d[8 + n + m["at"]:8 + n + e]) for m, e in zip(head, ends) if m["name"] not in but]
def write(path, ms, before=()):
    head = []; blob = []; at = 0
    for m, d in before: head.append(dict(m, at=at)); blob.append(d); at += len(d)
    for m in ms:
        n = len(m.q); d = np.round(m.q * 32767).astype("<i2").tobytes() + np.round(np.c_[m.hips, m.root] * 4000).clip(-32767, 32767).astype("<i2").tobytes() + (m.down[:, 0] + 2 * m.down[:, 1]).astype("u1").tobytes(); d += b"\0" * (-len(d) % 2)
        lift = getattr(m, "lift", None); d += b"" if lift is None else np.round(lift * 4000).astype("<i2").tobytes()
        head.append(dict(name=m.name, frames=n, fps=round(float(m.fps), 4), loop=bool(m.loop), travel=round(float(m.travel), 4), at=at, off=int(m.marks.get("off", 0)), land=int(m.marks.get("land", 0)), apex=int(m.marks.get("apex", 0)), lift=lift is not None, top=round(m.marks.get("top", 0.), 4), edge=round(m.marks.get("edge", 0.), 4))); blob.append(d); at += len(d)
    j = json.dumps(dict(motions=head)).encode(); j += b" " * (-len(j) % 4); open(path, "wb").write(struct.pack("<4sI", b"FVM1", len(j)) + j + b"".join(blob)); return at
if __name__ == "__main__":
    import sys
    out = sys.argv[1] + "/Assets/_Friendvale/Art/People/Resources/People/Motions"; os.makedirs(out, exist_ok=True)
    for g in "mf":
        some = "standing" in sys.argv[2:]; ms = standing(g) if some else everything(g); f = f"{out}/{g}.bytes"      # "standing": only the standing-about moves are made again, the rest stays as it is
        print(g, write(f, ms, kept(f, {m.name for m in ms}) if some else ()), "bytes")

        for m in ms: print("  ", m.name, len(m.q), "frames", round((len(m.q) - 1) / m.fps, 2), "s", "travel", round(m.travel, 2), "down L/R", m.down.mean(0).round(2), "hips", m.hips[:, 1].min().round(2), m.hips[:, 1].max().round(2), m.marks)
