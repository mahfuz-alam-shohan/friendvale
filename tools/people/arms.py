"""Arms and hands of the standing-about moves: a hand on the chin stays on the chin when `upright` has levelled the head, and arms lie on the
body and on each other instead of inside. The recordings were made on another body, without a shirt."""
import numpy as np, skeleton as sk
from scipy.spatial import cKDTree
I = sk.INDEX; TORSO = [I[b] for b in ("Hips", "Spine", "Chest", "UpperChest")]
THICK = dict(elbow=.047, wrist=.030, hand=.020, upper=.052)          # half as thick as the arm in its sleeve
_shape = {}
def shape(w, g):
    """How far an ordinary shirt stands out from the middle of the body, by height (2 cm) and direction (10 degrees)."""
    if g in _shape: return _shape[g]
    rest = w.rest(g); mid = rest[TORSO[1]]; all_ = []
    for t in [e["id"] for e in w.cat["tops"] if e["sex"] == g]:
        far = np.zeros((60, 36)); p = w.model(f"{t}_{g}")[0]; on = np.isin(p.B, TORSO)
        k = ((p.W * on).sum(1) > .85) & (p.P[:, 1] > rest[0][1] - .1); d = p.P[k][:, [0, 2]] - mid[[0, 2]]
        np.maximum.at(far, (((p.P[k][:, 1] - .7) / .02).astype(int).clip(0, 59), ((np.degrees(np.arctan2(d[:, 0], d[:, 1])) % 360) / 10).astype(int) % 36), np.linalg.norm(d, axis=1)); up = np.maximum.reduce([np.roll(far, j, 1) for j in (-1, 0, 1)]); all_.append(np.maximum.reduce([up, np.r_[up[1:], up[-1:]], np.r_[up[:1], up[:-1]]]))
    _shape[g] = np.median(all_, 0); return _shape[g]
_face = {}
def face(w, g):
    """The skin of a face, from the chin up."""
    if g not in _face: p = w.model("m03" if g == "m" else "f04")[0]; H = w.rest(g)[I["Head"]]; k = (p.slice < 1) & (p.P[:, 1] > H[1] - .045) & (np.abs(p.B[:, 0] - 5) < 6); _face[g] = cKDTree(p.P[k] - H), p.P[k] - H
    return _face[g]
def inside(p, rad, P, R, rest, far):
    """Points (n, 3): how deep they are in the body, and the way out."""
    y = np.stack([np.einsum("nji,nj->ni", R[:, b], p - P[:, b]) + rest[b] for b in TORSO], 1); mid = rest[TORSO[1]]
    lo = np.array([-9, rest[TORSO[1]][1], rest[TORSO[2]][1], rest[TORSO[3]][1]]); k = np.clip((y[:, 2, 1][:, None] >= lo).sum(1) - 1, 0, 3); n = np.arange(len(p)); q = y[n, k]
    d = q[:, [0, 2]] - mid[[0, 2]]; r = np.linalg.norm(d, axis=1); a = (np.degrees(np.arctan2(d[:, 0], d[:, 1])) % 360) / 10 - .5; h = (q[:, 1] - .7) / .02 - .5
    i, j = np.floor(h).astype(int), np.floor(a).astype(int); u, v = h - i, a - j; F = lambda i, j: far[np.clip(i, 0, 59), j % 36]
    skin = (F(i, j) * (1 - u) + F(i + 1, j) * u) * (1 - v) + (F(i, j + 1) * (1 - u) + F(i + 1, j + 1) * u) * v; out = np.c_[d[:, 0], 0 * r, d[:, 1]] / np.maximum(r, 1e-6)[:, None]
    return np.where((skin > 0) & (h > 0) & (h < 40), skin + rad - r, -1), np.einsum("nij,nj->ni", np.stack([R[:, b] for b in TORSO], 1)[n, k], out)
def nearest(a, b, c, d):
    """Where two pieces ab and cd come closest: share along each."""
    u, v, w = b - a, d - c, a - c; A, B, C, D, E = ((x * y).sum(1) for x, y in ((u, u), (u, v), (v, v), (u, w), (v, w))); s = np.clip((B * E - C * D) / np.maximum(A * C - B * B, 1e-9), 0, 1)
    t = np.clip((B * s + E) / np.maximum(C, 1e-9), 0, 1); return np.clip((B * t - D) / np.maximum(A, 1e-9), 0, 1), t
def ease(x, n):
    """The most asked for a little before and after, then smooth: no jerk when arms come together."""
    m = np.pad(x, ((n, n), (0, 0)), "edge"); k = np.hanning(2 * n + 3)[1:-1]; k /= k.sum(); return np.stack([np.convolve(m[:, i], k, "valid") for i in range(x.shape[1])], 1)
def bend(R, P, x, E, W, rest, between):
    """Shoulder stays, wrist goes to W, elbow as near to E as the arm's lengths allow; the hand keeps its turn."""
    a, f, h = I["Arm" + x], I["ForeArm" + x], I["Hand" + x]; la, lb = np.linalg.norm(rest[f] - rest[a]), np.linalg.norm(rest[h] - rest[f]); S = P[:, a]; v = W - S; d = np.linalg.norm(v, axis=1); v = v / d[:, None]; e = np.clip(d, abs(la - lb) + .01, la + lb - .002)
    s = E - S; s = s - (s * v).sum(1, keepdims=True) * v; s /= np.maximum(np.linalg.norm(s, axis=1, keepdims=True), 1e-6); k = (la * la + e * e - lb * lb) / (2 * e); el = S + v * k[:, None] + s * np.sqrt(np.maximum(la * la - k * k, 0))[:, None]; wr = S + v * e[:, None]
    A = between(P[:, f] - S, el - S); B = between(P[:, h] - P[:, f], wr - el); R[:, a] = A @ R[:, a]; R[:, f] = B @ R[:, f]
def turn(axis, a):
    """Turns (n, 3, 3) round an axis (n, 3) by a (n)."""
    x, y, z = axis.T; K = np.zeros((len(axis), 3, 3)); K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -z, y, z, -x, -y, x; s, c = np.sin(a)[:, None, None], (1 - np.cos(a))[:, None, None]; return np.eye(3) + s * K + c * K @ K
LOOSE = dict(m=(6.5, -7, -5, 15), f=(4., -5, -4, 13))              # degrees: upper arm out and back, forearm in and forward
def hang(R, P, g, rest, between, places, h):
    """Arms that only hang were recorded straight, held off the body, with flat hands: a shop dummy's. They come in to the thigh, the elbow gives, fingers curl. A hand that does something is left alone."""
    out, back, inn, fwd = np.radians(LOOSE[g]); n = len(R); q = R[:, I["UpperChest"]]; side_ = q[:, :, 0] * [1, 0, 1]; side_ /= np.linalg.norm(side_, axis=1, keepdims=True); ahead = np.cross(side_, [0, 1., 0]); down = np.array([0, -1., 0])
    for x, s in (("L", -1), ("R", 1)):
        a, f, w = I["Arm" + x], I["ForeArm" + x], I["Hand" + x]; u = P[:, w] - P[:, a]; ang = np.degrees(np.arccos(-u[:, 1] / np.linalg.norm(u, axis=1))); u2 = P[:, f] - P[:, a]; ang2 = np.degrees(np.arccos(-u2[:, 1] / np.linalg.norm(u2, axis=1))); k = np.clip((26 - np.maximum(ang, ang2)) / 10, 0, 1)
        m = 7; k = np.pad(k, m, "edge"); k = np.min([k[i:len(k) - 2 * m + i] for i in range(2 * m + 1)], 0); k = ease(k[:, None], 7)[:, 0]; k = k * k * (3 - 2 * k)
        if k.max() == 0: continue
        up, low = u2, P[:, w] - P[:, f]; mean = lambda v: (v * k[:, None]).sum(0) / k.sum()                    # its own small swing stays
        def way(o, z): return down * np.cos(o) * np.cos(z) + s * side_ * np.sin(o) - ahead * -np.sin(z)
        la, lb = np.linalg.norm(rest[f] - rest[a]), np.linalg.norm(rest[w] - rest[f]); E = P[:, a] + way(out, back) * la + (up - mean(up)) * .7; W = E + way(inn, fwd) * lb + (low - mean(low)) * .7
        kk = k[:, None]; E = P[:, f] * (1 - kk) + E * kk; W = P[:, w] * (1 - kk) + W * kk; old = P[:, w] - P[:, f]; tw = R[:, w].copy(); th = [R[:, I[b + x]].copy() for b in ("Thumb", "Fingers", "Tips")]
        bend(R, P, x, E, W, rest, between); P2 = places(R, h, g); B = between(old, P2[:, w] - P2[:, f])
        # the hand follows the forearm, its back a little forward; the fingers close by the same axis they bend on
        R[:, w] = B @ tw; R[:, I["Thumb" + x]] = B @ th[0]; along = np.einsum("nij,j->ni", R[:, w], (rest[w + 2] - rest[w]) / np.linalg.norm(rest[w + 2] - rest[w])); palm = np.einsum("nij,j->ni", R[:, w], [0, -1., 0]); ax = np.cross(along, palm); ax /= np.linalg.norm(ax, axis=1, keepdims=True)
        T = turn(along, k * np.radians(14) * s); R[:, w] = T @ R[:, w]; R[:, I["Thumb" + x]] = T @ R[:, I["Thumb" + x]]; F = T @ turn(ax, k * np.radians(20)) @ B; R[:, I["Fingers" + x]] = F @ th[1]; R[:, I["Tips" + x]] = T @ turn(ax, k * np.radians(46)) @ B @ th[2]
        P = places(R, h, g)
    return P
def settle(R, h, R0, h0, g, w, fps, places, between):
    """R, h: levelled; R0, h0: as recorded."""
    far = shape(w, g); rest = w.rest(g)[:len(sk.NAMES)]; R = R.copy(); hang(R, places(R, h, g), g, rest, between, places, h); P0 = places(R0, h0, g); P = places(R, h, g); hd = I["Head"]; top = np.array([0, .09, .03])
    for x in "LR":                                                      # hands at the face go where the face went
        hand = I["Hand" + x]; at0 = P0[:, hd] + R0[:, hd] @ top; tip = P0[:, I["Tips" + x]]; k = np.clip((.30 - np.linalg.norm(tip - at0, axis=1)) / .14, 0, 1); k = k * k * (3 - 2 * k)
        if k.max() == 0: continue
        T = R[:, hd] @ np.swapaxes(R0[:, hd], 1, 2); W = P[:, hd] + np.einsum("nij,nj->ni", T, P0[:, hand] - P0[:, hd]); d = ease((W - P[:, hand]) * k[:, None], max(1, fps // 8)); bend(R, P, x, P[:, I["ForeArm" + x]] + d * .3, P[:, hand] + d, rest, between); P = places(R, h, g)
        tree, skin = face(w, g); tip = np.einsum("nji,nj->ni", R[:, hd], P[:, I["Tips" + x]] + (P[:, I["Tips" + x]] - P[:, I["Fingers" + x]]) * .35 - P[:, hd]); d, i = tree.query(tip); k = np.clip((.17 - d) / .06, 0, 1); k = k * k * (3 - 2 * k); d = np.einsum("nij,nj->ni", R[:, hd], (skin[i] - tip) * (k * np.maximum(d - .012, 0) / np.maximum(d, 1e-6))[:, None])
        print(f"   {x} fingertips {np.min(tree.query(tip)[0]) * 100:.1f} cm from the face at the nearest"); d = ease(d, max(1, fps // 5)); bend(R, P, x, P[:, I["ForeArm" + x]] + d * .4, P[:, hand] + d, rest, between); P = places(R, h, g)
    P = places(R, h, g); E = {x: P[:, I["ForeArm" + x]].copy() for x in "LR"}; W = {x: P[:, I["Hand" + x]].copy() for x in "LR"}; tips = {x: P[:, I["Tips" + x]] - W[x] for x in "LR"}; S = {x: P[:, I["Arm" + x]] for x in "LR"}
    for _ in range(40):
        for x in "LR":
            for t in (.25, .5, .75, 1.):
                d, o = inside(E[x] * (1 - t) + W[x] * t, THICK["elbow"] * (1 - t) + THICK["wrist"] * t, P, R, rest, far); d = np.maximum(d, 0)[:, None] * o * .5; E[x] += d * (1 - t); W[x] += d * t
            for t in (.5, 1.): d, o = inside(W[x] + tips[x] * t, THICK["hand"] * .6, P, R, rest, far); W[x] += np.maximum(d, 0)[:, None] * o * .5
        # arm on arm: the one lying further out gives way, most of all
        for a in range(3):
            for b in range(3):
                seg = lambda x, i: ((S[x], E[x]), (E[x], W[x]), (W[x], W[x] + tips[x]))[i]; r = lambda i: (THICK["upper"], (THICK["elbow"] + THICK["wrist"]) / 2, THICK["hand"])[i]
                if a == 0 and b == 0: continue
                (p, q), (c, e) = seg("L", a), seg("R", b); s, t = nearest(p, q, c, e); n = (p + (q - p) * s[:, None]) - (c + (e - c) * t[:, None]); l = np.linalg.norm(n, axis=1); deep = np.maximum(r(a) + r(b) - l, 0) * .5; n = n / np.maximum(l, 1e-6)[:, None]
                mid = P[:, I["Chest"]]; outL = np.linalg.norm(((p + q) / 2 - mid)[:, [0, 2]], axis=1) > np.linalg.norm(((c + e) / 2 - mid)[:, [0, 2]], axis=1)
                for x, i, u, sign, far_out in (("L", a, s, 1, outL), ("R", b, t, -1, ~outL)):
                    D = (n * sign) * (deep * np.where(far_out, .8, .2))[:, None]
                    if i == 0: E[x] += D * u[:, None]
                    elif i == 1: E[x] += D * (1 - u)[:, None]; W[x] += D * u[:, None]
                    else: W[x] += D
        for x in "LR":                                                  # lengths of the arm
            la, lb = np.linalg.norm(rest[I["ForeArm" + x]] - rest[I["Arm" + x]]), np.linalg.norm(rest[I["Hand" + x]] - rest[I["ForeArm" + x]])
            v = E[x] - S[x]; E[x] = S[x] + v * (la / np.linalg.norm(v, axis=1))[:, None]; v = W[x] - E[x]; W[x] = E[x] + v * (lb / np.linalg.norm(v, axis=1))[:, None]
    moved = 0
    for x in "LR": dE, dW = ease(E[x] - P[:, I["ForeArm" + x]], fps // 4), ease(W[x] - P[:, I["Hand" + x]], fps // 4); moved = max(moved, np.linalg.norm(dW, axis=1).max()); bend(R, P, x, P[:, I["ForeArm" + x]] + dE, P[:, I["Hand" + x]] + dW, rest, between)
    N = places(R, h, g); deep = max(inside(N[:, I["ForeArm" + x]] * (1 - t) + N[:, I["Hand" + x]] * t, THICK["elbow"] * (1 - t) + THICK["wrist"] * t, N, R, rest, far)[0].max() for x in "LR" for t in (.25, .5, .75, 1.)); was = max(inside(P[:, I["ForeArm" + x]] * (1 - t) + P[:, I["Hand" + x]] * t, THICK["elbow"] * (1 - t) + THICK["wrist"] * t, P, R, rest, far)[0].max() for x in "LR" for t in (.25, .5, .75, 1.))
    print(f"   arms: up to {was * 100:.1f} cm inside the body before, {deep * 100:.1f} after, hands moved up to {moved * 100:.1f} cm"); return R
