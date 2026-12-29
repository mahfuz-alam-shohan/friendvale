"""Pictures of a finished car on this computer, with the same sums as the game's shader (Art/Cars/.../Car.shader).
python3 show.py out.png name [colour] [lod] [view ...]; views are named in VIEWS or given as x,y,z,tx,ty,tz,fov."""
import math
import os
import pickle
import sys

import moderngl
import numpy as np
from PIL import Image

from look import view

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SKY = ROOT + "/Assets/_Friendvale/Art/Sky/{}/sky.hdr"
#        sun colour, strength, exposure, sky light, side light, ground light, night, saturation, grade
MOODS = {"Noon": ((1, .96, .88), 2.6, .56, (.6, .72, .92), (.6, .67, .76), (.44, .46, .36), 0., .88, (1, 1, 1)),
         "Morning": ((1, .89, .70), 3.1, .8, (.62, .72, .9), (.66, .67, .72), (.44, .44, .34), 0., .88, (1.03, 1, .95)),
         "Evening": ((1, .73, .5), 3.1, .8, (.64, .66, .88), (.75, .68, .70), (.48, .42, .38), .35, .88, (1.04, .985, .97)),
         "Night": ((.62, .76, 1), .85, 1.05, (.44, .54, .76), (.4, .49, .7), (.28, .32, .4), 1., .66, (.82, .98, 1.24))}
SUNS = {"Noon": (52, -35), "Morning": (24, -70), "Evening": (21, 115), "Night": (42, 150)}


def read_hdr(path):
    d = open(path, "rb").read()
    i = d.index(b"\n\n") + 2
    j = d.index(b"\n", i)
    q = d[i:j].split()
    h, w = int(q[1]), int(q[3])
    p, out = j + 1, np.zeros((h, w, 4), np.uint8)
    if d[p] != 2 or d[p + 1] != 2:
        out = np.frombuffer(d, np.uint8, h * w * 4, p).reshape(h, w, 4)
    else:
        a = np.frombuffer(d, np.uint8)
        for y in range(h):
            p += 4
            for c in range(4):
                x = 0
                while x < w:
                    n = a[p]
                    if n > 128:
                        out[y, x:x + n - 128, c] = a[p + 1]; x += n - 128; p += 2
                    else:
                        out[y, x:x + n, c] = a[p + 1:p + 1 + n]; x += n; p += 1 + n
    return out[..., :3].astype(float) * 2. ** (out[..., 3:].astype(float) - 136)


def lin(c): return np.asarray(c, float) ** 2.2


def street(mood):
    """What the paint mirrors: the time's sky, a line of trees and roofs, the road. 512 x 256."""
    f = f"/tmp/env_{mood}.npy"
    if os.path.exists(f):
        return np.load(f)
    m = MOODS[mood]
    if os.path.getsize(SKY.format(mood)) > 1000:
        s = read_hdr(SKY.format(mood))
        k = s.shape[0] // 256
        s = s[:256 * k, :512 * k].reshape(256, k, 512, k, 3).mean((1, 3))
        s = np.minimum(s, 6.)
    else:   # the photo is not on this computer: a drawn sky with some clouds
        rng = np.random.default_rng(5)
        n = 0
        for o in range(5):
            g = rng.random((4 * 2 ** o + 1, 8 * 2 ** o))
            g[:, -1] = g[:, 0]
            n = n + np.asarray(Image.fromarray(g.astype("f4")).resize((512, 512), Image.BICUBIC))[:256] * .5 ** o
        e = np.clip((.5 - (np.arange(256) + .5) / 256) * 2, 0, 1)[:, None, None]
        s = lin(m[3]) * (np.array([.62, .80, 1.12]) * e ** .5 + np.array([1.15, 1.08, 1.0]) * (1 - e ** .5)) * np.ones((256, 512, 1))
        cl = np.clip((n - 1.02) * 2.6, 0, 1)[..., None] * np.clip(e * 6, 0, 1) * np.clip(1.4 - e * 1.2, 0, 1)
        s = s * (1 - cl) + cl * lin(m[4]) * 1.9
    s *= (lin(m[3]).mean() * 1.25) / max(1e-6, s[40:115].mean())
    el = (.5 - (np.arange(256) + .5) / 256)[:, None] * np.pi
    az = ((np.arange(512) + .5) / 512)[None] * 2 * np.pi
    tree = .11 + .05 * np.sin(az * 5) + .035 * np.sin(az * 13 + 1) + .02 * np.sin(az * 37) + .012 * np.sin(az * 71)
    amb = lin(m[4])
    green = np.stack(np.broadcast_arrays(*[amb[i] * v * (1 + .5 * np.sin(az * 23 + el * 40) * np.sin(az * 57)) for i, v in enumerate((.10, .16, .06))]), -1)
    road = np.stack(np.broadcast_arrays(*[amb[i] * .30 * np.ones_like(az) + 0 * el for i in range(3)]), -1)
    t = np.clip((el - tree) / .02 + .5, 0, 1)[..., None]
    g = np.clip(-el / .05 + .3, 0, 1)[..., None]
    out = (green * (1 - g) + road * g) * (1 - t) + s * t
    np.save(f, out)
    return out


COMMON = """#version 330
uniform sampler2D env; uniform sampler2DShadow shad; uniform mat4 L; uniform vec3 eye, sun, sunCol, skyL, sideL, groundL, grade; uniform float expo, night, sat;
const float PI=3.14159265;
vec3 amb(vec3 n){ return n.z>=0.? mix(sideL,skyL,n.z): mix(sideL,groundL,-n.z); }
vec3 tone(vec3 c){ c*=expo; c=clamp((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14),0.,1.); float l=dot(c,vec3(.2126,.7152,.0722)); return mix(vec3(l),c,sat)*grade; }
float lit(vec3 p){ vec4 q=L*vec4(p,1.); vec3 u=q.xyz*.5+.5; float s=0.; for(int i=-1;i<2;i++)for(int j=-1;j<2;j++) s+=texture(shad,vec3(u.xy+vec2(i,j)*.0011,u.z-.0018)); return s/9.; }
vec3 mirror(vec3 r,float lod){ return textureLod(env,vec2(atan(r.y,r.x)/(2.*PI)+.5,acos(clamp(r.z,-1.,1.))/PI),lod).rgb; }
"""
VS = """#version 330
uniform mat4 M; uniform vec4 spin; uniform float steer; in vec3 p; in vec3 n; in vec2 uv; in vec4 k; out vec3 P; out vec3 N; out vec2 U; flat out ivec4 K; out float A;
void main(){ P=p; N=n; U=uv; K=ivec4(k); A=k.x; gl_Position=M*vec4(p,1.); }"""
CAR = COMMON + """
uniform sampler2DArray colT, surT; uniform vec3 paint; uniform float lamps; uniform int glassPass;
in vec3 P; in vec3 N; in vec2 U; flat in ivec4 K; in float A; out vec4 o;
void main(){
  float ao=A/255.; int kind=K.y; int layer=K.w&3; bool top=(K.w&4)!=0; float flip=(K.w&8)!=0?-1.:1.;
  vec3 v=normalize(eye-P), g=normalize(N);
  vec4 c=texture(colT,vec3(U,layer)), s=texture(surT,vec3(U,layer));
  vec3 t=normalize(top? cross(g,vec3(0,1,0)): cross(vec3(0,0,1),g)+vec3(1e-4,0,0))*flip, b=cross(g,t)*flip;
  if(layer==2){ t=vec3(1,0,0); b=vec3(0,0,1); }
  vec2 d=(s.rg*2.-1.); vec3 n=normalize(g+t*d.x+b*d.y);
  int k7=kind&7;
  float a=c.a; vec3 base=c.rgb; bool glass=k7==3, lamp=k7==1||k7==2;
  float pm=(glass||lamp||k7==4)?0.:a;
  base*=mix(vec3(1.),paint,pm);
  float metal=smoothstep(.15,.5,s.b);
  float sh=lit(P+g*.01)*clamp(dot(g,sun)*8.,0.,1.); float nl=max(0.,dot(n,sun))*sh; vec3 h=normalize(v+sun); float nh=max(0.,dot(n,h)), nv=max(0.,dot(n,v));
  vec3 am=amb(n)*ao;
  vec3 lig=sunCol*nl+am;
  vec3 colr=base*lig*(1.-metal);
  // under the clear coat: fine metal flakes catch the light softly
  colr+=pm*paint*(sunCol*nl*pow(nh,14.)*.9+am*.25*pow(nv,3.));
  vec3 f0=mix(vec3(s.b),base,metal); float f5=pow(1.-nv,5.);
  vec3 fr=f0+(max(vec3(s.a*s.a),f0)-f0)*f5; if(s.b<.005) fr*=0.;
  vec3 r=reflect(-v,n); float lod=(1.-s.a)*7.;
  float hide=mix(1.,clamp(ao*1.6,0.,1.),clamp(.6-r.z,0.,1.));
  vec3 mi=mirror(r,lod)*hide;
  float pw=exp2(1.+s.a*10.); vec3 sp=sunCol*nl*pow(nh,pw)*fr*pw*.05;
  colr+=mi*fr+sp;
  vec3 glow=vec3(0.);
  if(lamp){ float is1=1.-step(.15,abs(a-.33)), is3=step(.85,a); glow=c.rgb*(k7==1?(is1*(.6+.8*lamps)+is3*3.*lamps):(is1*(.25+1.6*lamps))); }
  if(k7==4) glow=c.rgb*a*(.35+.9*night);
  float al=1.;
  if(glass){ al= glassPass==1? clamp(a+max(fr.g*1.0,.0)+.30,0.,1.):1.; if(glassPass==1) colr=(base*lig*.6*max(a,.3)+mi*fr+sp)/max(al,.05); }
  o=vec4(pow(tone(colr)+glow*(1.-.0),vec3(1./2.2)),al);
}"""
GROUND = COMMON + """
uniform sampler2D blob; in vec3 P; out vec4 o; in vec3 N; in vec2 U; flat in ivec4 K; in float A;
float hash(vec2 p){ return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
float noi(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
void main(){ vec3 v=normalize(eye-P); float d=length(P.xy);
  float g=noi(P.xy*90.)*.5+noi(P.xy*28.)*.3+noi(P.xy*2.)*.35; vec3 base=vec3(.115,.115,.118)*(.62+.6*g);
  float ao=texture(blob,P.xy/vec2(8.,5.)+.5).r;
  vec3 c=base*(sunCol*max(0.,sun.z)*lit(P+vec3(0,0,.004))+amb(vec3(0,0,1))*ao);
  float f=pow(1.-max(0.,v.z),5.)*.25; c+=mirror(reflect(-v,vec3(0,0,1)),6.)*f*ao;
  float hz=smoothstep(14.,60.,d); c=mix(c,mirror(normalize(vec3(P.xy-eye.xy,.0)+vec3(0,0,.02)),4.),hz);
  o=vec4(pow(tone(c),vec3(1./2.2)),1.); }"""
SKYF = COMMON + """
in vec2 q; out vec4 o; uniform mat4 I; void main(){ vec4 p=I*vec4(q,1.,1.); vec3 d=normalize(p.xyz/p.w-eye); o=vec4(pow(tone(mirror(d,2.2)),vec3(1./2.2)),1.); }"""

VIEWS = {"front": (4.7, 3.3, 1.35, .15, 0, .62, 34), "side": (0, 7.6, 1.05, 0, 0, .68, 36), "rear": (-4.8, 3.3, 1.45, -.15, 0, .65, 34), "nose": (6.2, .6, 1.0, 0, 0, .68, 26),
         "tail": (-6.2, .7, 1.05, 0, 0, .7, 26), "low": (3.7, 2.2, .55, .3, 0, .6, 42), "driver": (-.62, .37, 1.22, 2., .2, .95, 75), "in": (.35, 2.1, 1.45, .1, 0, .75, 45),
         "wheel": (2.6, 2.6, .7, 1.43, .8, .36, 24), "lamp": (3.5, 1.5, .95, 2.1, .5, .62, 26), "above": (3.5, 3.5, 5., 0, 0, .3, 36), "taillamp": (-3.7, 1.6, 1.05, -2.2, .4, .8, 28), "far": (12, 9, 1.7, 0, 0, .7, 30)}


class Show:
    def __init__(s, w=1280, h=720, folder="/tmp/cars"):
        s.w, s.h, s.folder = w, h, folder
        c = s.ctx = moderngl.create_standalone_context(backend="egl")
        s.car = c.program(vertex_shader=VS, fragment_shader=CAR)
        s.ground = c.program(vertex_shader=VS, fragment_shader=GROUND)
        s.sky = c.program(vertex_shader="#version 330\nin vec2 p; out vec2 q; void main(){ q=p; gl_Position=vec4(p,.99999,1.); }", fragment_shader=SKYF)
        s.dep = c.program(vertex_shader="#version 330\nuniform mat4 M; in vec3 p; void main(){ gl_Position=M*vec4(p,1.); }", fragment_shader="#version 330\nvoid main(){}")
        s.fbo = c.framebuffer([c.renderbuffer((w, h), 4, samples=4)], c.depth_renderbuffer((w, h), samples=4))
        s.out = c.framebuffer([c.renderbuffer((w, h), 4)])
        s.items = []

    def load(s, name, colour=(.35, .02, .03), lod=0, at=(0, 0, 0), yaw=0., lamps=0.):
        m = pickle.load(open(f"{s.folder}/{name}.pkl", "rb"))[lod]
        a = np.radians(yaw)
        R = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
        V, N = m["V"] @ R.T + at, m["N"] @ R.T
        d = np.concatenate([V, N, m["uv"], np.stack([m["ao"] * 255, m["kind"], m["bone"], m["layer"] + 4 * m["top"] + 8 * m["flip"]], 1)], 1).astype("f4")
        T = m["T"]
        k = m["kind"][T[:, 0]]
        c = s.ctx
        def vao(t, p=None):
            return c.vertex_array(p or s.car, [(c.buffer(d[t.ravel()].tobytes()), "3f 3f 2f 4f", "p", "n", "uv", "k")]) if len(t) else None
        def arr(kind, comp):
            im = np.asarray(Image.open(f"{s.folder}/{name}_{kind}.png"))
            h = im.shape[0] // 3
            data = im.reshape(3, h, im.shape[1], 4)[:, ::-1].astype("f4") / 255
            if kind == "colour":
                data = np.concatenate([np.where(data[..., :3] <= .04045, data[..., :3] / 12.92, ((data[..., :3] + .055) / 1.055) ** 2.4), data[..., 3:]], 3).astype("f4")
            t = c.texture_array((im.shape[1], h, 3), 4, data.astype("f2").tobytes(), dtype="f2")
            t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 4.; t.repeat_x = t.repeat_y = False
            return t
        shade = c.vertex_array(s.dep, [(c.buffer(V[T[k != 3].ravel()].astype("f4").tobytes()), "3f", "p")])
        s.items.append(dict(solid=vao(T[(k != 3) & (k != 5)]), glass=vao(T[k == 3]), shade=shade, col=arr("colour", 4), sur=arr("surface", 4), paint=colour, lamps=lamps, at=at, yaw=yaw, lod=lod))
        return s

    def mood(s, name):
        s.m = MOODS[name]; s.name = name
        e = street(name).astype("f4")
        s.env = s.ctx.texture((512, 256), 3, e[:, :].tobytes(), dtype="f4"); s.env.build_mipmaps(); s.env.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        s.env.repeat_y = False
        el, az = map(math.radians, SUNS[name])
        s.sun = np.array([math.cos(el) * math.sin(-az + .3), math.cos(el) * math.cos(az), math.sin(el)])
        c = s.ctx
        u = np.cross(s.sun, [0, 0, 1.]); u /= np.linalg.norm(u); w = np.cross(u, s.sun)
        L = np.eye(4); L[0, :3], L[1, :3], L[2, :3] = u / 7, w / 7, -s.sun / 12
        s.L = L
        t = c.depth_texture((3072, 3072)); f = c.framebuffer(depth_attachment=t); f.use(); f.clear(depth=1.); c.enable(moderngl.DEPTH_TEST); c.disable(moderngl.CULL_FACE)
        s.dep["M"].write(L.T.astype("f4").tobytes())
        for i in s.items: i["shade"].render()
        t.compare_func = "<="; t.filter = (moderngl.LINEAR, moderngl.LINEAR); t.repeat_x = t.repeat_y = False
        s.shad = t
        # soft dark patch under the cars
        g = np.ones((320, 512))
        yy, xx = np.mgrid[0:320, 0:512]
        X, Y = (xx + .5) / 512 * 8 - 4, (yy + .5) / 320 * 5 - 2.5
        for i in s.items:
            a = np.radians(i["yaw"]); dx, dy = X - i["at"][0], Y - i["at"][1]
            lx, ly = dx * np.cos(a) + dy * np.sin(a), -dx * np.sin(a) + dy * np.cos(a)
            q = np.maximum(np.abs(lx) - 2.05, 0) ** 2 + np.maximum(np.abs(ly) - .66, 0) ** 2
            g *= 1 - .92 * np.exp(-q / .055)
        s.blob = c.texture((512, 320), 1, g.astype("f4").tobytes(), dtype="f4"); s.blob.filter = (moderngl.LINEAR, moderngl.LINEAR); s.blob.repeat_x = s.blob.repeat_y = False
        q = np.array([(-90, -90, 0), (90, -90, 0), (90, 90, 0), (-90, -90, 0), (90, 90, 0), (-90, 90, 0)], "f4")
        s.gv = c.vertex_array(s.ground, [(c.buffer(q.tobytes()), "3f", "p")])
        s.sv = c.vertex_array(s.sky, [(c.buffer(np.array([-1, -1, 3, -1, -1, 3], "f4").tobytes()), "2f", "p")])
        return s

    def shot(s, v):
        v = VIEWS[v] if isinstance(v, str) else v
        eye, at, fov = v[:3], v[3:6], v[6]
        M = view(eye, at, fov, s.w, s.h)
        c = s.ctx
        s.fbo.use(); c.clear(.6, .7, .8); c.enable(moderngl.DEPTH_TEST)
        s.env.use(0); s.shad.use(1); s.blob.use(4)
        for p in (s.car, s.ground, s.sky):
            for k, val in (("env", 0), ("shad", 1), ("blob", 4), ("colT", 2), ("surT", 3), ("eye", tuple(map(float, eye))), ("sun", tuple(s.sun)), ("sunCol", tuple(lin(s.m[0]) * s.m[1])), ("skyL", tuple(lin(s.m[3]))),
                           ("sideL", tuple(lin(s.m[4]))), ("groundL", tuple(lin(s.m[5]))), ("expo", s.m[2]), ("night", s.m[6]), ("sat", s.m[7]), ("grade", s.m[8])):
                if k in p: p[k] = val
            if "M" in p: p["M"].write(M.T.astype("f4").tobytes())
            if "L" in p: p["L"].write(s.L.T.astype("f4").tobytes())
        s.sky["I"].write(np.linalg.inv(M).T.astype("f4").tobytes())
        c.disable(moderngl.DEPTH_TEST); s.sv.render(); c.enable(moderngl.DEPTH_TEST)
        c.disable(moderngl.CULL_FACE); s.gv.render()
        c.enable(moderngl.CULL_FACE); c.front_face = "ccw"
        for i in s.items:
            i["col"].use(2); i["sur"].use(3); s.car["paint"] = tuple(lin(i["paint"])) ; s.car["lamps"] = i["lamps"]; s.car["glassPass"] = 0
            i["solid"].render()
        for i in s.items:
            i["col"].use(2); i["sur"].use(3); s.car["paint"] = tuple(lin(i["paint"])); s.car["glassPass"] = 1 if i["lod"] == 0 else 0
            if i["lod"] == 0: c.enable(moderngl.BLEND); c.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
            i["glass"].render(); c.disable(moderngl.BLEND)
        c.copy_framebuffer(s.out, s.fbo)
        return Image.frombytes("RGB", (s.w, s.h), s.out.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM)


if __name__ == "__main__":
    out, name = sys.argv[1:3]
    colour = eval(sys.argv[3]) if len(sys.argv) > 3 else (.62, .05, .07)
    lod = int(sys.argv[4]) if len(sys.argv) > 4 else 0
    views = sys.argv[5:] or ["front", "side", "rear", "nose"]
    mood = os.environ.get("MOOD", "Noon")
    big = len(views) == 1
    s = Show(*((1600, 900) if big else (1000, 562))).load(name, colour, lod, lamps=float(MOODS[mood][6] > .2)).mood(mood)
    ims = [s.shot(v if v in VIEWS else tuple(map(float, v.split(",")))) for v in views]
    k = 1 if big else 2
    im = Image.new("RGB", (s.w * k, s.h * ((len(ims) + k - 1) // k)))
    for i, a in enumerate(ims): im.paste(a, (i % k * s.w, i // k * s.h))
    im.save(out)
