"""Draws a car that tools/cars/hurt crashed, with the same sums as Car.shader (_HURT).
python3 see.py <bent.bin> <car> <out.png> [paint] [burnt] [view...]"""
import math
import os
import struct
import sys

import moderngl
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "../ready"))
import show as W
from marks import P, CARS

W.VS = W.VS.replace("in vec4 x,c;", "in vec4 x,c; in float h; uniform vec4 flat_, axles; out float HH;").replace("void main(){ P=p;", """
void main(){ vec3 q=p; if(c.x>.5 && c.x<4.5){ float f=c.x<1.5?flat_.x:c.x<2.5?flat_.y:c.x<3.5?flat_.z:flat_.w; float low=.075*f; float under=max(0.,low-q.y); q.y+=under; float s=sign(q.x); q.x+=s*under*.55*(abs(q.x)>axles.x?1.:-1.); q.y-=low; }
  P=q; HH=h;""").replace("M*vec4(p,1.)", "M*vec4(q,1.)")
W.CAR = W.CAR.replace("flat in float B; out vec4 o;", "flat in float B; in float HH; out vec4 o; uniform sampler2D webT; uniform float burnt;")
W.CAR = W.CAR.replace("normalize(N)", "(gl_FrontFacing?1.:-1.)*normalize(N)")
W.CAR = W.CAR.replace("  float dark=c.a", """  vec2 oc=vec2(abs(P.z)-abs(P.x)+.3*(P.z-P.x),P.y-.6*abs(P.x)-.1*abs(P.z))*.8; float bad=clamp(HH,0.,1.), crk=0.;
  if(B<15.5){
    float g1=texture(dustT,oc*1.9).r, g2=texture(dustT,oc.yx*.83+.37).r, mk=g1*.5+g2*.5+bad*bad*.24;
    float prim=pm*smoothstep(.61,.67,mk)*step(.03,bad), steel=pm*smoothstep(.67,.73,mk)*step(.03,bad);
    base=mix(base,vec3(.16,.155,.147),prim*.9); base=mix(base,vec3(.34,.34,.345),steel*.8); metal=max(metal,steel*.6);
    gleam=mix(gleam,mix(.12,.5,steel),max(prim,steel)); flakes*=1.-prim;
    float notp=1.-step(.02,pm); base*=1.-.55*bad*notp; metal*=1.-.6*bad*notp;
    if(HH<-.01){ base=vec3(-HH*.42)*(.6+.8*g1); metal=.35; gleam=.42; }
    if(burnt>.01){ float s_=clamp(burnt*1.6-.5+g2*.6,0.,1.); float old=g1*.35+g2*.65; vec3 soot=mix(vec3(.016,.015,.0145),mix(vec3(.030,.028,.027),mix(vec3(.085,.080,.076),vec3(.090,.052,.034),smoothstep(.40,.75,g1)),pm),smoothstep(.36,.78,old)); base=mix(base,soot,s_); metal*=1.-s_; gleam*=1.-.8*s_; flakes*=1.-s_; }
  } else { if(burnt>.01){ base=mix(base,vec3(.034,.030,.026),burnt); gleam*=1.-.85*burnt; } if(HH>.5) crk=texture(webT,X.xy*.5+.5).r; }
  float dark=c.a""", 1)
W.CAR = W.CAR.replace("  colr=mix(colr,colr+vec3(0.),open_);", "  colr=mix(colr,(am+sunCol*.35)*.62,crk*.8);").replace("al=mix(1.,clamp(.42+fr.g*1.2,0.,1.),open_);", "al=mix(1.,clamp(.42+fr.g*1.2+crk*.8,0.,1.),open_);")


def bent(path):
    d = open(path, "rb").read()
    at, out = 0, []
    for _ in range(4):
        n, s, g = struct.unpack("<iii", d[at:at + 12]); at += 12
        p = np.frombuffer(d, P, n, at); at += n * P.itemsize
        t = np.frombuffer(d, "<u2", s + g, at).astype(int).reshape(-1, 3); at += 2 * (s + g)
        out.append(dict(V=p["v"].astype(float), N=p["n"][:, :3] / 32767., h=p["n"][:, 3] / 32767., X=p["x"] / 32767., C=p["c"].astype(float), U=p["u"] / 65535., solid=t[:s // 3], glass=t[s // 3:]))
    return out, struct.unpack("<i", d[at:at + 4])[0]


class Show(W.Show):
    def load(s, m, name, wheels=0, burnt=0., paint=(.42, .03, .03), finish=(.36, 0, 0), lamps=(.35, .2, 0)):
        c, F = s.ctx, np.array([-1., 1, 1])
        x = m["X"].copy()
        w = m["C"][:, 0] > 15.5
        x[~w] = np.concatenate([m["X"][~w, :3] * F, -m["X"][~w, 3:]], 1)
        d = np.concatenate([m["V"] * F, m["N"] * F, m["U"], x, m["C"], m["h"][:, None]], 1).astype("f4")
        vao = lambda t: c.vertex_array(s.car, [(c.buffer(d[t[:, ::-1].ravel()].tobytes()), "3f 3f 2f 4f 4f 1f", "p", "n", "u", "x", "c", "h")]) if len(t) else None
        def tex(k, srgb):
            im = np.asarray(Image.open(f"{CARS}/{name}_{k}.png").convert("RGBA")) / 255.
            if srgb: im = np.concatenate([np.where(im[..., :3] <= .04045, im[..., :3] / 12.92, ((im[..., :3] + .055) / 1.055) ** 2.4), im[..., 3:]], 2)
            t = c.texture((im.shape[1], im.shape[0]), 4, im[::-1].astype("f2").tobytes(), dtype="f2")
            t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 4.
            return t
        g = m["glass"][m["C"][m["glass"][:, 0], 0] < 23.5]
        shade = c.vertex_array(s.dep, [(c.buffer((m["V"] * F)[m["solid"].ravel()].astype("f4").tobytes()), "3f", "p")])
        s.items.append(dict(solid=vao(m["solid"]), glass=vao(g), shade=shade, col=tex("color", True), sur=tex("surface", False), paint=paint, finish=finish, lamps=lamps))
        i = np.asarray(Image.open(CARS + "/dust.png").convert("RGB"))[..., 1]
        s.web = c.texture(i.shape[::-1], 1, i[::-1].tobytes()); s.web.build_mipmaps(); s.web.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); s.web.repeat_x = s.web.repeat_y = False
        s.car["webT"], s.car["burnt"] = 6, burnt
        # the picture is mirrored, so left and right change places
        s.car["flat_"] = tuple(float(wheels >> k & 1) for k in (0, 1, 2, 3)); s.car["axles"] = (.8, .345, 1.49, -1.49)
        return s

    def shot(s, v):
        s.web.use(6)
        # folded metal shows its back too
        s.ctx_cull = moderngl.CULL_FACE
        moderngl.CULL_FACE = 0
        try: return super().shot(v)
        finally: moderngl.CULL_FACE = s.ctx_cull


if __name__ == "__main__":
    a = sys.argv[1:]
    L, wheels = bent(a[0])
    paint = tuple(float(x) for x in a[3].split(",")) if len(a) > 3 else (.42, .03, .03)
    S = Show(1280, 720).load(L[0], a[1], wheels, float(a[4]) if len(a) > 4 else 0., paint).mood("Noon")
    V = [(-3.6, 1.45, 5.0, -.1, .55, .5, 32), (3.4, 1.3, 4.6, .1, .55, .4, 34)]
    O = Image.new("RGB", (1280, 1444))
    for i, v in enumerate(V): O.paste(S.shot(v), (0, i * 724))
    O.save(a[2])
