"""Pictures of a finished car on this computer with the same sums as Car.shader, to judge it before the game does. x left, y up, z forward."""
import math
import os
import sys

import moderngl
import numpy as np
from PIL import Image


#        sun colour, strength, exposure, sky light, side light, ground light, night, saturation, grade, horizon as shown
MOODS = {"Noon": ((1, .93, .80), 2.7, .52, (.615, .685, .80), (.635, .65, .67), (.48, .455, .365), 0., .89, (1, 1, 1)),
         "Morning": ((1, .89, .70), 3.1, .8, (.62, .72, .9), (.66, .67, .72), (.44, .44, .34), 0., .88, (1.03, 1, .95)),
         "Evening": ((1, .79, .56), 2.85, .8, (.61, .64, .79), (.71, .66, .65), (.46, .41, .35), .35, .88, (1.02, .99, .96)),
         "Night": ((.62, .76, 1), .85, 1.05, (.44, .54, .76), (.4, .49, .7), (.28, .32, .4), 1., .66, (.82, .98, 1.24))}
SUNS = {"Noon": (52, -35), "Morning": (24, -70), "Evening": (21, 115), "Night": (42, 150)}
lin = lambda c: np.asarray(c, float) ** 2.2

COMMON = """#version 330
uniform sampler2DShadow shad; uniform mat4 L; uniform vec3 eye, sun, sunCol, skyL, sideL, groundL, grade; uniform float expo, night, sat;
uniform sampler2D street;
vec3 amb(vec3 n){ return n.y>=0.? mix(sideL,skyL,n.y): mix(sideL,groundL,-n.y); }
vec3 tone(vec3 c){ c*=expo; c=clamp((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14),0.,1.); float l=dot(c,vec3(.2126,.7152,.0722)); return mix(vec3(l),c,sat)*grade; }
float lit(vec3 p){ vec4 q=L*vec4(p,1.); vec3 u=q.xyz*.5+.5; float s=0.; for(int i=-1;i<2;i++)for(int j=-1;j<2;j++) s+=texture(shad,vec3(u.xy+vec2(i,j)*.0008,u.z-.0015)); return s/9.; }
// What shines back: sky (brighter low down), one row of trees and houses, the road. The row is one picture; the rest are sums.
vec3 mirror(vec3 r, float smooth_){
  float w=mix(.55,.03,smooth_);
  vec3 sky=mix(sideL*2.3,skyL*vec3(.85,1.0,1.25),smoothstep(0.,.6,r.y));
  vec2 uv=vec2(atan(r.x,r.z)/6.2831853+.5, clamp(r.y*1.6+.5,0.,1.));
  vec4 row=textureLod(street,uv,(1.-smooth_)*6.);
  vec3 low=mix(row.rgb*sideL*1.0, groundL*.42, smoothstep(.02,-.05-w*.4,r.y));
  float t=smoothstep(-w*.5,w*.5,row.a-.5+w*.0);
  return mix(sky,low,r.y<-.05?1.:row.a);
}
"""
VS = """#version 330
uniform mat4 M; in vec3 p,n; in vec2 u; in vec4 x,c; out vec3 P,N; out vec2 U; out vec4 X; out vec3 F; flat out float B;
void main(){ P=p;N=n;U=u;X=x;F=c.yzw/255.;B=c.x; gl_Position=M*vec4(p,1.); }"""
CAR = COMMON + """
uniform sampler2D colT, surT, dustT; uniform vec3 paint; uniform vec3 finish; uniform vec3 lamps; uniform int clear_;
in vec3 P,N; in vec2 U; in vec4 X; in vec3 F; flat in float B; out vec4 o;
void main(){
  vec4 c=texture(colT,U), s=texture(surT,U);
  vec3 v=normalize(eye-P), g=normalize(N), t=normalize(X.xyz), b=cross(g,t)*X.w;
  vec3 n=normalize(g+t*(s.r*2.-1.)+b*(s.g*2.-1.));
  float pm=clamp(c.a*2.-1.,0.,1.), open_=1.-clamp(c.a*2.,0.,1.);
  if(B<15.5) open_=0.;
  float shine=smoothstep(.75,.95,s.b), main_=smoothstep(.3,.45,s.b)*step(.01,F.x);
  float metal=s.b*(1.-clamp(F.x+F.y+F.z,0.,1.));
  float lamp=clamp(F.x+F.y+F.z,0.,1.), flakes=pm*finish.y, gleam=mix(s.a,min(s.a,finish.x),pm);
  vec3 base=c.rgb+paint*pm*(.88-.16*finish.y);
  float dark=c.a<.55?1.:clamp(pm*1.3,0.,1.);
  if(finish.z>.01){
    float lies=texture(dustT,vec2(abs(P.z)-abs(P.x)+.3*(P.z-P.x),P.y-.6*abs(P.x)-.1*abs(P.z))*.8).r, low=clamp(1.-P.y*1.35,0.,1.);
    float dust=finish.z*(1.-lamp*.7)*clamp((low*low*.55+clamp(n.y,0.,1.)*.13+.05)*(.3+1.4*lies),0.,1.);
    base=mix(base,vec3(.27,.235,.185),dust); metal*=1.-dust; gleam*=1.-.85*dust; flakes*=1.-dust; open_*=1.-.55*dust; }
  float ns=dot(n,sun), sh=ns>0.?lit(P+g*.012):0.; float nl=max(ns,0.)*sh;
  vec3 am=amb(n);
  float nv=max(dot(n,v),0.), f5=pow(1.-nv,5.);
  vec3 h=normalize(v+sun); float nh=max(dot(n,h),0.);
  vec3 colr=base*(1.-metal)*(sunCol*nl+am);
  vec3 r=reflect(-v,n);
  colr+=flakes*paint*(sunCol*nl*pow(nh,12.)*1.4+amb(normalize(r+n*.5))*(.62*nv));     // flakes under the lacquer
  vec3 f0=mix(vec3(.04+.03*flakes),c.rgb,metal), fr=(f0+clamp(vec3(gleam)-f0,0.,1.)*f5)*smoothstep(.1,.6,gleam+metal);
  float pw=exp2(1.+gleam*9.), clear=smoothstep(.42,.62,gleam+metal);
  vec3 seen=mix(amb(r),mirror(r,gleam),clear);
  colr+=seen*fr*dark+sunCol*nl*pow(nh,pw)*fr*mix(pw*.04+.3,pw*.12+1.,pm);
  colr+=c.rgb*(shine*dot(F,lamps)+main_*F.x*max(0.,lamps.x-1.)*2.);
  float al=1.;
  if(clear_==1){ al=mix(1.,clamp(.42+fr.g*1.2,0.,1.),open_); }
  colr=mix(colr,colr+vec3(0.),open_);
  o=vec4(pow(tone(colr),vec3(1./2.2)),al);
}"""
GROUND = COMMON + """
uniform vec4 box; in vec3 P,N,F; in vec2 U; in vec4 X; flat in float B; out vec4 o;
float hash(vec2 p){ return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
float noi(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
void main(){ vec3 v=normalize(eye-P); float d=length(P.xz);
  float g=noi(P.xz*90.)*.5+noi(P.xz*28.)*.3+noi(P.xz*2.)*.35; vec3 base=vec3(.115,.115,.118)*(.62+.6*g);
  vec2 q=max(abs(P.xz-box.xy)-box.zw,0.); float ao=1.-.85*exp(-dot(q,q)/.05);
  vec3 c=base*(sunCol*max(0.,sun.y)*lit(P+vec3(0,.004,0))+amb(vec3(0,1,0))*ao);
  float hz=smoothstep(14.,60.,d); c=mix(c,mirror(normalize(vec3(P.x-eye.x,.4,P.z-eye.z)),.3),hz);
  o=vec4(pow(tone(c),vec3(1./2.2)),1.); }"""
SKYF = COMMON + """
in vec2 q; out vec4 o; uniform mat4 I; void main(){ vec4 p=I*vec4(q,1.,1.); vec3 d=normalize(p.xyz/p.w-eye); o=vec4(pow(tone(mirror(d,.9)),vec3(1./2.2)),1.); }"""
VIEWS = {"front": (3.3, 1.35, 4.9, 0, .6, .1, 34), "side": (7.6, 1.05, 0, 0, .68, 0, 36), "rear": (3.3, 1.45, -4.8, 0, .65, -.1, 34), "nose": (.7, 1.0, 6.4, 0, .68, 0, 24), "tail": (-.8, 1.05, -6.3, 0, .7, 0, 24),
         "driver": (.36, 1.18, -.42, .2, .9, 2., 75), "in": (2.1, 1.5, .5, .1, .75, -.1, 42), "wheel": (2.6, .7, 2.6, .8, .36, 1.49, 22), "lamp": (1.7, .95, 3.7, .55, .62, 2.1, 26), "above": (3.5, 5., 3.5, 0, .3, 0, 36), "far": (9, 1.7, 14, 0, .7, 0, 26)}


def dust(n=256):
    """How dust lies: fine grain in soft patches. Repeats in both directions."""
    rng = np.random.default_rng(8)
    f = np.fft.fftfreq(n) * n
    x, y = np.meshgrid(f, f)
    def cloud(size):
        g = np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * np.exp(-((x * size) ** 2 + (y * size) ** 2) * 2 * (np.pi / n) ** 2)).real
        return (g - g.mean()) / g.std()
    d = .46 + .10 * cloud(20) + .07 * cloud(6) + .05 * cloud(2) + .08 * cloud(.6)
    return d.clip(0, 1)


def street():
    """The row of trees and houses paint mirrors: 512 x 64, a says how solid. Drawn, not photographed."""
    rng = np.random.default_rng(3)
    x = np.arange(512) / 512 * 2 * np.pi
    top = .135 + .05 * np.sin(x * 3 + 1) + .04 * np.sin(x * 7) + .022 * np.sin(x * 17 + 2) + .012 * np.sin(x * 41)
    col = np.tile([.11, .17, .07], (512, 1)) * (1 + .35 * np.sin(x * 29) * np.sin(x * 11))[:, None]
    for _ in range(9):
        a, w = rng.integers(0, 512), rng.integers(16, 34)
        i = np.arange(a, a + w) % 512
        top[i] = rng.uniform(.10, .17); col[i] = np.array([.62, .55, .46]) * rng.uniform(.6, 1.05)
    e = (.5 - (np.arange(64) + .5) / 64) / 1.6 * -1
    e = ((np.arange(64) + .5) / 64 - .5) / 1.6
    a = np.clip((top[None] - e[:, None]) / .02 + .5, 0, 1)
    shade = np.clip(.55 + .45 * e[:, None] / .15, .4, 1)
    return np.concatenate([np.tile(col[None], (64, 1, 1)) * shade[..., None], a[..., None]], 2).astype("f4")


def view(eye, at, fov, w, h):
    f = np.array(at, float) - eye; f /= np.linalg.norm(f)
    r = np.cross(f, (0, 1, 0)); r /= np.linalg.norm(r); u = np.cross(r, f)
    R = np.eye(4); R[:3, :3] = [r, u, -f]; R[:3, 3] = -R[:3, :3] @ np.array(eye, float)
    t = 1 / math.tan(math.radians(fov / 2)); n, a = .05, 200
    P = np.zeros((4, 4)); P[0, 0], P[1, 1], P[2, 2], P[2, 3], P[3, 2] = t * h / w, t, -(a + n) / (a - n), -2 * a * n / (a - n), -1
    return P @ R


class Show:
    def __init__(s, w=1280, h=720):
        s.w, s.h = w, h
        c = s.ctx = moderngl.create_standalone_context(backend="egl")
        s.car, s.ground = c.program(vertex_shader=VS, fragment_shader=CAR), c.program(vertex_shader=VS, fragment_shader=GROUND)
        s.sky = c.program(vertex_shader="#version 330\nin vec2 p; out vec2 q; void main(){ q=p; gl_Position=vec4(p,.99999,1.); }", fragment_shader=SKYF)
        s.dep = c.program(vertex_shader="#version 330\nuniform mat4 M; in vec3 p; void main(){ gl_Position=M*vec4(p,1.); }", fragment_shader="#version 330\nvoid main(){}")
        s.fbo = c.framebuffer([c.renderbuffer((w, h), 4, samples=4)], c.depth_renderbuffer((w, h), samples=4))
        s.out = c.framebuffer([c.renderbuffer((w, h), 4)])
        s.items = []

    def load(s, levels, colour, surface, paint=(.35, .02, .03), finish=(.36, 0, 0), lod=0, lamps=(.35, .2, 0), at=(0, 0, 0), bits=True):
        m, c = levels[lod], s.ctx
        m = dict(m, glass=m['glass'][m['C'][m['glass'][:, 0], 0] < 23.5]) if len(m['glass']) else m      # the ground here has its own shade
        F = np.array([-1., 1, 1])
        d = np.concatenate([m["V"] * F + at, m["N"] * F, m["U"], m["X"][:, :3] * F, -m["X"][:, 3:], m["C"]], 1).astype("f4")
        vao = lambda t: c.vertex_array(s.car, [(c.buffer(d[t[:, ::-1].ravel()].tobytes()), "3f 3f 2f 4f 4f", "p", "n", "u", "x", "c")]) if len(t) else None
        def tex(im, srgb):
            im = im.copy()
            if bits:
                if srgb: im[..., :3] = np.round(np.where(im[..., :3] <= .0031308, im[..., :3] * 12.92, 1.055 * np.maximum(im[..., :3], 1e-9) ** (1 / 2.4) - .055) * 255) / 255; im[..., :3] = np.where(im[..., :3] <= .04045, im[..., :3] / 12.92, ((im[..., :3] + .055) / 1.055) ** 2.4)
                else: im = np.round(im * 255) / 255
            t = c.texture((im.shape[1], im.shape[0]), 4, im[::-1].astype("f2").tobytes(), dtype="f2")
            t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 4.
            return t
        q = surface.copy(); q[..., :2] = q[..., :2] * .5 + .5
        tri = m["solid"]
        shade = c.vertex_array(s.dep, [(c.buffer((m["V"] * F + at)[tri.ravel()].astype("f4").tobytes()), "3f", "p")])
        s.items.append(dict(solid=vao(m["solid"]), glass=vao(m["glass"]), shade=shade, col=tex(colour, True), sur=tex(q, False), paint=paint, finish=finish, lamps=lamps))
        return s

    def mood(s, name):
        s.m = MOODS[name]
        c = s.ctx
        st = street()
        s.st = c.texture((512, 64), 4, st.tobytes(), dtype="f4"); s.st.build_mipmaps(); s.st.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); s.st.repeat_y = False
        d = np.round(dust() * 255).astype('u1'); s.du = c.texture(d.shape[::-1], 1, d.tobytes()); s.du.build_mipmaps(); s.du.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR)
        el, az = map(math.radians, SUNS[name])
        s.sun = np.array([math.cos(el) * math.cos(az + .6), math.sin(el), math.cos(el) * math.sin(az + .9)]); s.sun /= np.linalg.norm(s.sun)
        u = np.cross(s.sun, [0, 1., 0]); u /= np.linalg.norm(u); w = np.cross(u, s.sun)
        L = np.eye(4); L[0, :3], L[1, :3], L[2, :3] = u / 5, w / 5, -s.sun / 12
        s.L = L
        t = c.depth_texture((3072, 3072)); f = c.framebuffer(depth_attachment=t); f.use(); f.clear(depth=1.); c.enable(moderngl.DEPTH_TEST); c.disable(moderngl.CULL_FACE)
        s.dep["M"].write(L.T.astype("f4").tobytes())
        for i in s.items: i["shade"].render()
        t.compare_func = "<="; t.filter = (moderngl.LINEAR, moderngl.LINEAR); t.repeat_x = t.repeat_y = False
        s.shad = t
        q = np.array([(-90, 0, -90), (90, 0, -90), (90, 0, 90), (-90, 0, -90), (90, 0, 90), (-90, 0, 90)], "f4")
        s.gv = c.vertex_array(s.ground, [(c.buffer(q.tobytes()), "3f", "p")])
        s.sv = c.vertex_array(s.sky, [(c.buffer(np.array([-1, -1, 3, -1, -1, 3], "f4").tobytes()), "2f", "p")])
        return s

    def shot(s, v):
        v = VIEWS[v] if isinstance(v, str) else v
        eye, M, c = v[:3], view(v[:3], v[3:6], v[6], s.w, s.h), s.ctx
        s.fbo.use(); c.clear(.6, .7, .8); c.enable(moderngl.DEPTH_TEST)
        s.shad.use(1); s.st.use(0); s.du.use(4)
        for p in (s.car, s.ground, s.sky):
            for k, val in (("street", 0), ("shad", 1), ("colT", 2), ("surT", 3), ("dustT", 4), ("eye", tuple(map(float, eye))), ("sun", tuple(s.sun)), ("sunCol", tuple(lin(s.m[0]) * s.m[1])), ("skyL", tuple(lin(s.m[3]))),
                           ("sideL", tuple(lin(s.m[4]))), ("groundL", tuple(lin(s.m[5]))), ("expo", s.m[2]), ("night", s.m[6]), ("sat", s.m[7]), ("grade", s.m[8]), ("box", (0, -.1, .62, 1.95))):
                if k in p: p[k] = val
            if "M" in p: p["M"].write(M.T.astype("f4").tobytes())
            if "L" in p: p["L"].write(s.L.T.astype("f4").tobytes())
        s.sky["I"].write(np.linalg.inv(M).T.astype("f4").tobytes())
        c.disable(moderngl.DEPTH_TEST | moderngl.CULL_FACE); s.sv.render(); c.enable(moderngl.DEPTH_TEST); s.gv.render()
        c.enable(moderngl.CULL_FACE)
        for k in (0, 1):
            for i in s.items:
                if i[("solid", "glass")[k]] is None: continue
                i["col"].use(2); i["sur"].use(3); s.car["paint"], s.car["finish"], s.car["lamps"], s.car["clear_"] = tuple(lin(i["paint"])), i["finish"], i["lamps"], k
                if k: c.enable(moderngl.BLEND); c.blend_func = moderngl.SRC_ALPHA, moderngl.ONE_MINUS_SRC_ALPHA
                i[("solid", "glass")[k]].render(); c.disable(moderngl.BLEND)
        c.copy_framebuffer(s.out, s.fbo)
        return Image.frombytes("RGB", (s.w, s.h), s.out.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM)
