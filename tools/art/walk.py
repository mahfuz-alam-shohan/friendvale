"""Does the world stand still while one walks through it? Places leaves and grass here, without Unity, with the same sums as
Foliage.shader and Grass.shader, from every step of a walk, and says how far their corners wander over the ground.
A house scores 0 (a tuft that thins away where it stands does too). Also draws the steps, to look at.

    python3 tools/art/walk.py numbers                    before and now, for each quality
    python3 tools/art/walk.py pictures <folder>          the same steps, before and now
Needs numpy, pillow and moderngl.
"""
import math, os, struct, sys
import numpy as np

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/_Friendvale/Art/Nature/")
NEAR, FAR, GRASS = (20, 38, 55), (55, 85, 120), (20, 28, 38)      # TreeField, GrassField: Low, Medium, High
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-6)


def models():
    d = open(ART + "plants.bytes", "rb").read(); o = 8; out = {}
    for _ in range(struct.unpack_from("<i", d, 4)[0]):
        n, = struct.unpack_from("<i", d, o); name = d[o + 4:o + 4 + n].decode(); o += 4 + n; nv, nt = struct.unpack_from("<ii", d, o); o += 8
        def a(t, w, k=nv):
            nonlocal o
            r = np.frombuffer(d, t, k * w, o).reshape(k, w); o += r.nbytes; return r
        out[name] = dict(v=a("<f4", 3), n=a("<f4", 3), uv=a("<f4", 2), k=a("<f4", 2), co=a("u1", 4) / 255., t=a("<u2", 1, nt).reshape(-1, 3).astype("i4"))
    return out


def forward(yaw, pitch):
    y, p = math.radians(yaw), math.radians(pitch); return np.array([math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p)])


def leaves(m, at, yaw, size, eye, ahead, now, swap):
    """Foliage.shader, Spread: corners, normals."""
    c, s = math.cos(math.radians(yaw)), math.sin(math.radians(yaw)); R = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    w, n = m["v"] @ R.T * size + at, unit(m["n"] @ R.T); co = m["co"]; leaf = co[:, 1] > .25
    d = math.hypot(at[0] - eye[0], at[2] - eye[2]); grow = np.clip((d - swap[0]) * swap[1], 0, 1) if swap[1] > 0 else 1; shrink = np.clip((d - swap[2]) * swap[3], 0, 1)
    if not (grow > .99 and shrink < .5): w = np.where(leaf[:, None], w, at)
    f = np.broadcast_to(-ahead, w.shape) if now else unit(eye - w)
    up = np.where(co[:, 1:2] > .75, [0., 1, 0], n * [1, .3, 1] - [0, .25, 0]); r = unit(np.cross(up, f) + [1e-5, 0, 0]); g = min(grow, 1 - shrink); q = (co[:, 2:4] - .502) * 3.2 * size * g
    if now: q = q * np.clip((np.linalg.norm(w - eye, axis=1, keepdims=True) - .8) * .8, 0, 1)      # closes up right in front of the camera
    off = np.where(leaf[:, None], r * q[:, :1] + np.cross(f, r) * q[:, 1:], 0)
    return w + off, np.where(leaf[:, None], unit(n + off * .75 / size), n), np.full(len(w), min(grow, 1 - shrink))


def grass(g, eye, ahead, now, reach):
    """Grass.shader, vert: corners, how much of each tuft stands."""
    a = g["root"][:, [0, 2]] - eye[[0, 2]]; d = np.maximum(np.linalg.norm(a, axis=1), .01); a = a / d[:, None]; r = reach * g["far"]
    if now:
        stands = 1 - np.clip((d - r * .86) / (reach * .10), 0, 1); a = np.broadcast_to(unit(ahead[[0, 2]]), a.shape); up, side = g["corner"][:, 1], g["corner"][:, 0]
    else: stands = 1 - np.clip((d - r * .86) / (reach * .14), 0, 1); up = g["corner"][:, 1] * stands; side = g["corner"][:, 0] * (.4 + .6 * stands)
    w = g["root"] + np.stack([-a[:, 1] * -side, up * 0, a[:, 0] * -side], 1) + np.stack([a[:, 0] * .3, a[:, 0] * 0 + .95, a[:, 1] * .3], 1) * up[:, None]
    return np.where(stands[:, None] > (.1 if now else 0), w, g["root"]), stands


def meadow(rnd, x0, x1, z0, z1, wild):
    """GrassField.Clump: four tufts a square metre, each with the distance at which it is gone."""
    P = []
    for z in range(z0, z1):
        for x in range(x0, x1):
            if not wild(x, z): continue
            for q in range(4 + rnd.integers(2)):
                a, b, c, d = rnd.random(4); tall = q < 2 and rnd.random() < .25; cell = 4 + int(b * 2.99) if tall else int(b * 3.99)
                size, wide = (.62 + .42 * a, .85) if tall else (.2 + .24 * a * a + .04, 2.3); far = [.45 + .55 * d, .15 + .6 * c, .44 * c, .28 * c, .28 * c][q]
                P.append((x + rnd.random(), z + rnd.random(), cell, size, wide, far, rnd.random()))
    P = np.array(P); n = len(P); u, v0 = (P[:, 2] % 4 + .5) / 4, 1 - (P[:, 2] // 4 + 1) / 4 + .002; h = P[:, 3] * P[:, 4] / 2; o = np.zeros(n)
    quad = lambda *k: np.stack(k, 1).reshape(-1)
    return dict(root=np.repeat(np.stack([P[:, 0], o, P[:, 1]], 1), 4, 0), far=np.repeat(P[:, 5], 4), own=np.repeat(P[:, 6], 4), corner=np.stack([quad(-h, h, -h, h), quad(o, o, P[:, 3], P[:, 3]) * .9], 1),
                uv=np.stack([quad(u - .12, u + .12, u - .12, u + .12), quad(v0, v0, v0 + .22, v0 + .22)], 1), t=(np.arange(n)[:, None, None] * 4 + np.array([[0, 2, 1], [1, 2, 3]])).reshape(-1, 3))


M = models()
TREES = [("maple0", -5.5, 9, 40, 1), ("oak0", 6, 14, 200, 1), ("linden0", -6, 21, 90, 1), ("birch0", 6.5, 25, 10, 1), ("maple1", -6, 33, 300, 1), ("oak1", 6, 38, 150, 1), ("linden1", -6, 46, 20, 1), ("maple0", 6, 52, 70, 1),
         ("shrub0", 3.6, 7, 0, 1), ("wildbush", 4.5, 10.5, 50, 1), ("wildbush", -4.2, 14, 200, .8), ("shrub1", -3.5, 5.5, 20, 1)]
TREES = [t for t in TREES if t[0] in M]
FIELD = meadow(np.random.default_rng(4), -24, 24, -6, 60, lambda x, z: x < -3 or x > 2)


def step(z, level, now, yaw=0, pitch=8):
    """Everything as placed for a camera z metres along the walk: list of (kind, corners, normals, colours, uv, triangles, stands)."""
    eye, ahead, out = np.array([0, 2.6, z]), forward(yaw, pitch), []; near, far = NEAR[level], FAR[level]
    for k, (name, x, zz, turn, size) in enumerate(TREES):
        at = np.array([x, 0, zz], float); d = math.hypot(x, zz - z)
        for part, (m, sw, on) in enumerate(((M[name], (0, 0, near - 3, 1 / 3), d < near), (M.get(name + "#far"), (near - 6, 1 / 3.5, far - 4, .25), near - 6 < d < far))):
            if on and m: w, n, g = leaves(m, at, turn, size, eye, ahead, now, sw); out.append(("leaf", w, n, m["co"], m["uv"], m["t"], g, (k, part)))
    w, s = grass(FIELD, eye, ahead, now, GRASS[level]); g = FIELD; col = np.stack([.86 + .14 * g["own"]] * 3 + [s if now else s * 0 + 1], 1); out.append(("grass", w, np.broadcast_to([0., 1, 0], w.shape), col, g["uv"], g["t"], s, 0))
    return eye, ahead, out


def numbers():
    """How far a corner wanders over the ground for each metre walked, over what is in the picture nearer than 15 m, by its size in the picture."""
    for level, called in enumerate(("Low", "Medium", "High")):
        for now in (False, True):
            tot = {"turn, leaves": [0, 0], "turn, grass": [0, 0], "grow, grass": [0, 0]}
            for z in np.arange(0, 12, 1.):
                (eye, ahead, a), (_, _, b) = step(z, level, now), step(z + .25, level, now)
                other = {(B[0], B[7]): B for B in b}
                for A in a:
                    B = other.get((A[0], A[7]))
                    if B is None: continue
                    q = A[1] - eye; deep = q @ ahead; d = np.linalg.norm(q, axis=1); see = (deep > 1.2) & (d < 15) & (np.abs(q[:, 0]) < deep * 1.24); move = np.linalg.norm(B[1] - A[1], axis=1) * 4
                    if A[0] == "leaf": see &= (A[3][:, 1] > .25) & (np.minimum(A[6], B[6]) >= 1); k = "turn, leaves"; tot[k][0] += (move / d)[see].sum(); tot[k][1] += (1 / d)[see].sum()
                    else:
                        top = see & (FIELD["corner"][:, 1] > 0); same = (A[6] == 1) & (B[6] == 1); move = np.where((A[6] > .1) & (B[6] > .1) | (not now), move, 0)
                        for k, s in (("turn, grass", top & same), ("grow, grass", top & ~same & ((A[6] > 0) | (B[6] > 0)))): tot[k][0] += (move / d)[s].sum(); tot[k][1] += (1 / d)[top & ((A[6] > 0) | (B[6] > 0))].sum()
            print(f"{called:7}{'now' if now else 'before':7}", ", ".join(f"{k}: {100 * v / max(n, 1e-9):5.1f} cm a metre" for k, (v, n) in tot.items()))


class Draw:
    def __init__(s, size=(1280, 576)):
        import moderngl
        from PIL import Image
        s.gl = moderngl; s.size = size; s.c = c = moderngl.create_context(standalone=True, backend="egl"); s.ms = c.framebuffer([c.renderbuffer(size, 4, samples=4)], c.depth_renderbuffer(size, samples=4)); s.fb = c.framebuffer([c.renderbuffer(size, 4)])
        s.p = c.program(vertex_shader="#version 330\nin vec3 pos;in vec3 nrm;in vec4 col;in vec2 uv;uniform mat4 vp;out vec3 w,n;out vec4 k;out vec2 u;void main(){w=pos;n=nrm;k=col;u=uv;gl_Position=vp*vec4(pos,1.);}", fragment_shader="""#version 330
in vec3 w,n;in vec4 k;in vec2 u;uniform sampler2D sheet;uniform int kind;uniform vec3 eye;out vec4 o;const vec3 sun=vec3(.353,.788,-.504);
vec3 amb(float y){return y>=0.?mix(vec3(.36,.38,.41),vec3(.34,.43,.60),y):mix(vec3(.36,.38,.41),vec3(.20,.18,.11),-y);}
void main(){ vec4 t=texture(sheet,kind==0?w.xz*.25*vec2(.5):u); vec3 c; float a=1.;
 if(kind==1){a=clamp((t.a-.4)/max(fwidth(t.a),1e-4)+.5,0.,1.);if(a<.15)discard;vec3 N=normalize(n);float leaf=step(.25,k.g);c=t.rgb*(amb(N.y)*(.36+.74*k.r)+2.7*vec3(1.,.85,.6)*clamp(mix(dot(N,sun),dot(N,sun)*.8+.2,leaf),0.,1.)*clamp(k.r*1.25,0.,1.));}
 else if(kind==2){a=clamp((t.a-.35)/max(fwidth(t.a),1e-4)+.5,0.,1.)*k.a;if(a<.15)discard;c=t.rgb*k.r*(amb(1.)+2.7*vec3(1.,.85,.6)*.8);}
 else if(kind==0)c=(abs(w.x+.5)<2.5?vec3(.19,.18,.17)*(.8+t.g):t.rgb)*(amb(1.)+2.7*vec3(1.,.85,.6)*.75);
 else c=vec3(.42,.40,.36)*(amb(n.y)+2.7*vec3(1.,.85,.6)*max(0.,dot(n,sun)));
 c*=.52;c=clamp((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14),0.,1.);float f=clamp((distance(w,eye)-90.)/200.,0.,1.);o=vec4(pow(mix(c,vec3(.54,.73,.89),f),vec3(1./2.2)),a);}""")
        def sheet(f, m, crop=None):
            im = Image.open(ART + f).convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM); im = im.crop(crop) if crop else im; a = np.asarray(im) / 255.; a = np.dstack([np.where(a[..., :3] < .04045, a[..., :3] / 12.92, ((a[..., :3] + .055) / 1.055) ** 2.4), a[..., 3]]).astype("f2")
            t = c.texture(im.size, 4, a.tobytes(), dtype="f2"); t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); return t
        w, h = Image.open(ART + "land.jpg").size; q = min(w, h) if w != h else w // 2; s.tex = {"leaf": sheet("leaves.png", 0), "grass": sheet("groundcover.png", 0), "land": sheet("land.jpg", 0, (0, h - q, q, h))}

    def shot(s, eye, ahead, parts, posts=True):
        c, gl = s.c, s.gl; s.ms.use(); s.ms.clear(.54, .73, .89, 1, depth=1); c.enable(gl.DEPTH_TEST); c.enable_direct(0x809E)
        r = unit(np.cross([0, 1, 0], ahead)); V = np.eye(4); V[0, :3], V[1, :3], V[2, :3] = r, np.cross(ahead, r), ahead; V[:3, 3] = -V[:3, :3] @ eye; t = 1 / math.tan(math.radians(29)); n, f = .1, 400
        P = np.array([[t * s.size[1] / s.size[0], 0, 0, 0], [0, t, 0, 0], [0, 0, (f + n) / (f - n), -2 * f * n / (f - n)], [0, 0, 1, 0]]); s.p["vp"].write((P @ V).T.astype("f4").tobytes()); s.p["eye"].write(eye.astype("f4").tobytes())
        G = 300; ground = ("land", np.array([[-G, 0, -G], [G, 0, -G], [-G, 0, G], [G, 0, G]], float), np.tile([0., 1, 0], (4, 1)), np.ones((4, 4)), np.zeros((4, 2)), np.array([[0, 1, 2], [1, 3, 2]]))
        for kind, w, nr, col, uv, tri, *_ in [ground] + parts:
            s.tex[kind].use(0); s.p["kind"] = {"land": 0, "leaf": 1, "grass": 2}[kind]; vb = c.buffer(np.hstack([w, nr, col, uv]).astype("f4").tobytes()); ib = c.buffer(tri.astype("i4").tobytes()); va = c.vertex_array(s.p, [(vb, "3f 3f 4f 2f", "pos", "nrm", "col", "uv")], ib); va.render()
            for k in (va, vb, ib): k.release()
        c.copy_framebuffer(s.fb, s.ms); return np.frombuffer(s.fb.read(components=3), "u1").reshape(s.size[1], s.size[0], 3)[::-1]


if __name__ == "__main__":
    if sys.argv[1] == "numbers": numbers()
    else:
        from PIL import Image
        d = Draw(); os.makedirs(sys.argv[2], exist_ok=True)
        for now in (False, True):
            for i, z in enumerate((0, 1.5, 3)): Image.fromarray(d.shot(*step(z, 0, now))).save(f"{sys.argv[2]}/{'now' if now else 'before'}-{i}.png")
