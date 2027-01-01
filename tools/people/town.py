"""The townspeople's own moves: talking, fear, fists, falls. usage: town.py <repo> [strip.jpg]. Written beside the ordinary ones as m_town.bytes and f_town.bytes."""
import numpy as np, os, sys, motions as M, dressed, skeleton as sk
from film import LOOKS
I = M.I; ZERO = lambda n: np.zeros((n, 2)); _w = []
def wardrobe(repo=None):
    if not _w: _w.append(dressed.Wardrobe(repo or os.path.join(os.path.dirname(os.path.abspath(__file__)), "../.."))); M._wardrobe[:] = _w
    return _w[0]
def lowest(R, h, g):
    """The lowest point of the dressed body in every frame."""
    w = wardrobe(); q = w.dress(g, *LOOKS[g], lod=3); return np.array([dressed.skin(q, m)[0][:, 1].min() for m in M.matrices(R, h, g)])
def grounded(R, h, g):
    """Standing on the toes, lying on whatever is lowest: never in the ground, never above it."""
    h = M.settle(R, h, g); lie = np.clip((1.15 - M.places(R, h, g)[:, I["Head"], 1]) / .5, 0, 1); lie = lie * lie * (3 - 2 * lie); low = lowest(R, h, g); fix = np.where(low < 0, -low, -low * lie); return h + np.c_[0 * low, M.smooth(fix[:, None], 5)[:, 0], 0 * low]
def cut(path, g, a, b): R, h = M.clip(path, g); return R[a:b].copy(), h[a:b].copy()
def fist(g, open_hand):
    """Fingers folded right down into the palm, the thumb over them. (A left hand closes the other way round than a right one: +z, as Mover.Grip does.)"""
    q = open_hand.copy()
    for k, x in enumerate((-1, 1)): q[k * 3 + 1] = M.turn_z(np.array([-x * 1.35]))[0]; q[k * 3 + 2] = M.turn_z(np.array([-x * 1.7]))[0]
    return q
def ringed(R, h, g, name, hands, shortest, fps=30, still=True):
    """Finds the stretch that ends most like it began and closes the gap over its whole length: a loop on the spot."""
    if hands is not None: M.set_fingers(R, hands)
    R, h = M.face(R, h, M.yaw_of(R).mean(), h.mean(0)); L = M.locals_of(R); k = [i for i in range(len(sk.BONES)) if i not in M.FINGERS]; D = L[:, k]; V = np.gradient(D, axis=0); best = None; n = len(R)
    for i in range(0, n - shortest, 2):
        for j in range(i + shortest, n, 2):
            e = np.abs(D[i] - D[j]).mean() + 2 * np.abs(V[i] - V[j]).mean() + .6 * np.abs(h[i] - h[j]).sum()
            if best is None or e < best[0]: best = (e, i, j)
    _, i, j = best; R, h = closed(L[i:j + 1], h[i:j + 1])
    if fps != 30: t = np.linspace(0, len(R) - 1, int(round((len(R) - 1) / 30 * fps)) + 1); R, h = M.sample_turns(R, t), M.sample(h, t)
    h = M.settle(R, h, g); print(f"   {name}: {i} to {j}, off by {best[0]:.3f}"); n = len(R); return M.finish(name, R, h, ZERO(n), np.zeros(n), fps, M.feet_down(R, h, g, False, fps) if not still else np.ones((n, 2), bool), True)
def closed(L, h):
    n = len(L) - 1; w = np.linspace(-.5, .5, n + 1); gap = M.to_quat(np.swapaxes(L[0], 1, 2)[None] @ L[-1][None])[0]; gap *= np.sign(gap[:, 3:]); out = L.copy(); h = h - np.outer(w, h[-1] - h[0])
    for k in range(n + 1): g2 = gap * np.r_[1, 1, 1, 0] * -w[k]; g2[:, 3] = 1; out[k] = L[k] @ M.from_quat(g2 / np.linalg.norm(g2, axis=1, keepdims=True))
    return M.compose(out), h
def swung(a, b):
    """The smallest turn that brings one way onto another."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b
    if c < -.9999: k = np.cross(a, [0, 1, 0]); k /= np.linalg.norm(k); return 2 * np.outer(k, k) - np.eye(3)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + K + K @ K / (1 + c)
def about(axis, deg): a = np.radians(deg); k = np.asarray(axis, float); k = k / np.linalg.norm(k); K = np.array([[0, -k[2], k[1]], [k[2], 0, -k[0]], [-k[1], k[0], 0]]); return np.eye(3) + np.sin(a) * K + (1 - np.cos(a)) * K @ K
def rested(R, h, g):
    """The same body with no strength left in it: flat on its back, legs and arms down on the ground the way they already pointed, feet fallen outwards, the head to one side."""
    P = M.places(R[None], h[None], g)[0]; R = R.copy(); L = M.locals_of(R[None])[0]; up = np.array([0, 1., 0]); a = (P[I["Head"]] - P[I["Hips"]]) * [1, 0, 1]; a /= np.linalg.norm(a); flat = np.c_[np.cross(a, up), a, up]
    for b in ("Hips", "Spine", "Chest", "UpperChest"): R[I[b]] = flat
    h = np.array([h[0], .125, h[2]]); turn = 24. if (R[I["Head"]] @ [0, 0, 1]) @ flat[:, 0] > 0 else -24.
    def angle(d, zero): return np.degrees(np.arctan2(np.cross(zero, d) @ up, d @ zero))
    def put(name, child, way, low, base):
        """A bone in this direction over the ground, its far end `low` above it."""
        here = M.places(R[None], h[None], g)[0]; R[I[name]] = base; there = M.places(R[None], h[None], g)[0]; off = there[I[child]] - there[I[name]]; far = np.linalg.norm(off); y = np.clip((low - here[I[name]][1]) / far, -.9, .9); R[I[name]] = swung(off, way * np.sqrt(1 - y * y) + up * y) @ base
    for x, s in ((-1, "L"), (1, "R")):
        R[I["Shoulder" + s]] = flat
        d = (P[I["Foot" + s]] - P[I["Thigh" + s]]) * [1, 0, 1]; out = x * angle(d, -a) if np.linalg.norm(d) > .45 else 7.; out = np.clip(out, 5., 20.) * x; way = about(up, out) @ -a
        put("Thigh" + s, "Calf" + s, way, .085, about(way, 18. * x) @ flat); put("Calf" + s, "Foot" + s, about(up, out * .2) @ way, .075, about(way, 28. * x) @ flat)
        R[I["Foot" + s]] = about(way, 42. * x) @ about(flat[:, 0], -28.) @ flat; R[I["Toe" + s]] = R[I["Foot" + s]]
        d = (P[I["ForeArm" + s]] - P[I["Arm" + s]]) * [1, 0, 1]; out = np.clip(x * angle(d, -a), 28., 75.) * x; way = about(up, out) @ -a; put("Arm" + s, "ForeArm" + s, way, .055, flat)
        d = (P[I["Hand" + s]] - P[I["ForeArm" + s]]) * [1, 0, 1]; bend = np.clip(x * angle(d, way), 8., 60.) * x; put("ForeArm" + s, "Hand" + s, about(up, bend) @ way, .04, R[I["Arm" + s]]); R[I["Hand" + s]] = R[I["ForeArm" + s]]
    R[I["Neck"]] = about(a, turn * .4) @ flat; R[I["Head"]] = about(a, turn) @ flat
    hold = {I[b] for b in ("Hips", "Spine", "Chest", "UpperChest", "Neck", "Head")} | {I[b + s] for b in ("Shoulder", "Arm", "ForeArm", "Hand", "Thigh", "Calf", "Foot", "Toe") for s in "LR"}
    for i in range(1, len(sk.BONES)):
        if i not in hold: R[i] = R[sk.PARENT[i]] @ L[i]
    return R, h
def limp(R, h, g, over, more=0):
    """Nobody lies with the hips or the legs held up: over the last `over` pictures (and `more` new ones) everything sinks to the ground."""
    if more: R, h = np.concatenate([R, np.repeat(R[-1:], more, 0)]), np.concatenate([h, np.repeat(h[-1:], more, 0)])
    n = len(R); T, t = rested(R[-1], h[-1], g); q, e = M.to_quat(M.locals_of(R)), M.to_quat(M.locals_of(T[None]))[0]; e = e * np.sign((q[-1] * e).sum(-1, keepdims=True)); w = np.clip((np.arange(n) - (n - 1 - over)) / (over * .85), 0, 1); w = w * w * (3 - 2 * w); q = q * np.sign((q * e).sum(-1, keepdims=True)); q = q + (e - q) * w[:, None, None]
    return M.compose(M.from_quat(q / np.linalg.norm(q, axis=-1, keepdims=True))), h + (t - h) * w[:, None]
def move(name, path, g, a, b, hands, hit=None, ahead=None, lying=False, speed=1., turned=0., sinks=None):
    """A one-off move that takes the body along. `ahead`: which frames say what straight ahead is. `hit`: the frame that lands. `sinks`: how the last pictures go limp. `lying`: starts on the ground, faces where the feet point."""
    R, h = cut(path, g, a, b); M.set_fingers(R, hands)
    if speed != 1.: t = np.arange(0, len(R) - 1 + 1e-6, speed); R, h = M.sample_turns(R, t), M.sample(h, t)
    if sinks: R, h = limp(R, h, g, *sinks)
    P = M.places(R, h, g)
    if lying: d = (P[0, I["FootL"]] + P[0, I["FootR"]]) / 2 - P[0, I["Neck"]]; d = d if lying == "back" else -d; way = np.arctan2(d[0], d[2])
    else: way = np.median(M.yaw_of(R)[slice(*(ahead or (0, 6)))])
    R, h = M.face(R, h, way + turned, h[0]); h = grounded(R, h, g); n = len(R); yaw = np.zeros(n)
    end = np.arctan2(*(R[-1, 0] @ [0, 0, 1.])[[0, 2]])
    if lying: s = np.linspace(0, 1, n); yaw = end * s * s * (3 - 2 * s)
    root = M.smooth(h[:, [0, 2]], 7); root -= root[0]; h = h - np.r_[h[0, 0], 0, h[0, 2]]; down = M.feet_down(R, h, g, False, 30); down &= (M.places(R, h, g)[:, I["Head"], 1] > .9)[:, None]
    return M.finish(name, R, h, root, yaw, 30, down, False, marks=dict(land=0 if hit is None else int(round((hit - a) / speed))))
TALK = (  # name, recording (men, women), from and to in seconds (a pair: men, women), speeds as recorded; 12 pictures a second are enough for hands that talk
    ("talk_calm", ("gestic_talk_neutral_01",) * 2, 1, 7), ("talk_easy", ("gestic_talk_relaxed_01",) * 2, 1, 7), ("talk_tell", ("gestic_talk_neutral_03",) * 2, 1, 7), ("talk_excited", ("gestic_talk_excited_01",) * 2, 1, 7),
    ("talk_angry", ("gestic_talk_angry_01",) * 2, (1, 21), (7, 27)), ("talk_rage", ("gestic_talk_angry_02",) * 2, (15, 4), (20, 10)), ("talk_worried", ("gestic_talk_nervous_01",) * 2, 1, 6), ("listen", ("gestic_listen_accept_01",) * 2, 0, 6), ("refuse", ("gestic_listen_deny_01",) * 2, 0, 4),
    ("listen_angry", ("gestic_listen_angry_01", "idle_angry_01"), (2, 8.6), (9, 13.6)),
    ("laugh", ("gestic_laugh_loud",) * 2, 1, 5), ("shrug", ("gestic_shrug_02",) * 2, (.8, .7), (3.2, 3.6)), ("wave", ("wave_01",) * 2, 0, 4), ("cheer", ("cheer_02", "cheer_04"), 0, 5), ("phone", ("cell_phone_talk_01",) * 2, 3, 9))
# One big gesture of anger each, for a short line: the strongest seconds of the recordings, with the chest carried forward (degrees). 20 pictures a second: these arms are fast.
RANT = (("rant_up", ("gestic_talk_angry_01", "gestic_talk_angry_02"), (21.4, 5.3), (24.2, 7.5), 9), ("rant_away", ("gestic_talk_angry_01", "gestic_talk_angry_02"), (28.6, 9.9), (30.4, 12.1), 4),
        ("rant_jab", ("gestic_talk_angry_01", "gestic_talk_femalestressed_01"), (19.9, 10.7), (21.5, 12.5), 11), ("rant_what", ("gestic_talk_angry_02", "gestic_talk_angry_02"), (15.6, 24.6), (17.9, 26.2), 6))
ONCE = ("refuse", "shrug", "wave")
def leaning(R, h, g, most, fps):
    """The chest carried forward from the hips, in and out again; the head stays up."""
    n = len(R); t = np.arange(n) / fps; k = np.clip(np.minimum(t / .3, (t[-1] - t) / .45), 0, 1); k = np.radians(most) * k * k * (3 - 2 * k); R = R.copy()
    for i in range(1, len(sk.BONES)):
        up, p = [], i
        while p > 0: up.append(sk.NAMES[p]); p = sk.PARENT[p]
        if "Spine" not in up: continue
        share = (.35 if sk.NAMES[i] == "Spine" else .7 if sk.NAMES[i] == "Chest" else .45 if "Head" in up else 1) * k; c, s = np.cos(share), np.sin(share); o, z = np.ones(n), np.zeros(n)
        R[:, i] = np.stack([np.stack([o, z, z], -1), np.stack([z, c, -s], -1), np.stack([z, s, c], -1)], -2) @ R[:, i]
    return R, h
def talking(g, hands):
    out = []; own = lambda x: x[g == "f"] if isinstance(x, tuple) else x
    for name, src, lo, hi, *lean in TALK + RANT:
        R, h = M.captured(f"{g}_{own(src)}", g); lo = own(lo); hi = min(own(hi), (len(R) - 1) / 30); fps = 20 if lean else 12; way = np.median(M.yaw_of(R)); R, h = R[int(lo * 30):int(hi * 30) + 1], h[int(lo * 30):int(hi * 30) + 1]; t = np.linspace(0, len(R) - 1, int((len(R) - 1) / 30 * fps) + 1); R, h = M.sample_turns(R, t), M.sample(h, t)
        R, h = M.face(R, h, way if lean else M.yaw_of(R).mean(), h.mean(0)); n = len(R); loop = name not in ONCE and not lean
        if loop: R, h = closed(M.locals_of(R), h)
        if lean: R, h = leaning(R, h, g, lean[0], fps)
        out.append(M.finish(name, R, M.settle(R, h, g), ZERO(n), np.zeros(n), fps, np.ones((n, 2), bool), loop))
    return out
def everything(g):
    hands = M.relaxed(g); f = fist(g, hands); out = talking(g, hands)
    out.append(ringed(*cut("014/14_01", g, 482, 530), g, "guard", f, 30, 20)); out.append(ringed(*cut("079/79_73", g, 28, 160), g, "scared", hands, 60, 15)); out.append(ringed(*cut("079/79_72", g, 56, 150), g, "weep", hands, 50, 12))
    out += [move("punch_left", "014/14_01", g, 448, 480, f, hit=459), move("punch_right", "014/14_01", g, 868, 902, f, hit=882), move("punch_two", "014/14_02", g, 862, 906, f, hit=876), move("punch_wide", "002/02_05", g, 68, 108, f, hit=85), move("punch_low", "002/02_05", g, 240, 282, f, hit=259)]
    out += [move("back_off", "014/14_03", g, 520, 556, f), move("duck", "077/77_09", g, 46, 128, hands, speed=1.3)]
    out += [move("fall_back", "090/90_18", g, 14, 74, hands, sinks=(24,)), move("slip", "090/90_17", g, 74, 151, hands, ahead=(0, 8), sinks=(24, 16)), move("crumple", "113/113_08", g, 24, 176, hands, speed=2.2, sinks=(26, 6))]
    out += [move("get_up_back", "140/140_08", g, 34, 182, hands, lying="back", speed=1.5), move("get_up_front", "140/140_01", g, 28, 160, hands, lying="front", speed=1.5)]
    return out
if __name__ == "__main__":
    repo = sys.argv[1]; wardrobe(repo); made = {}
    for g in "mf":
        ms = made[g] = everything(g); print(g, M.write(f"{repo}/Assets/_Friendvale/Art/People/Resources/People/Motions/{g}_town.bytes", ms), "bytes")
        for m in ms: print(f"   {m.name:13}{len(m.q):4} pictures {(len(m.q) - 1) / m.fps:5.2f} s  goes {m.root[-1, 1]:5.2f} m, turns {np.degrees(m.root[-1, 2]):4.0f}  hit at {m.marks.get('land', 0) / m.fps:.2f}")
    if len(sys.argv) > 2:
        import stage; from PIL import Image, ImageDraw
        W, H, n = 120, 190, 14; S = stage.Stage(_w[0], (W, H)); ms = [(g, m) for g in "mf" for m in made[g]]; im = Image.new("RGB", (W * n * 2, H * ((len(ms) + 1) // 2)))
        for r, (g, m) in enumerate(ms):
            q = _w[0].dress(g, *LOOKS[g], lod=1); L = M.from_quat(m.q); L[:, 0] = M.turn_y(m.root[:, 2]) @ L[:, 0]; R = M.compose(L); h = np.einsum("nij,nj->ni", M.turn_y(m.root[:, 2]), m.hips) + np.c_[m.root[:, 0], 0 * m.root[:, 0], m.root[:, 1]]; A = M.matrices(R, h, g); half = len(made["m"]); x0, y0 = (r // half) * n * W, (r % half) * H
            for i in range(n): k = int(round(i / (n - 1) * (len(m.q) - 1))); c = h[k]; im.paste(Image.fromarray(S.draw([(q, *dressed.skin(q, A[k]))], (c[0] + 3.4, 1.3, c[2] + 2.6), (c[0], .85, c[2]), 34)), (x0 + i * W, y0))
            ImageDraw.Draw(im).text((x0 + 4, y0 + 2), f"{g} {m.name}", fill="black")
        im.save(sys.argv[2], quality=88)
