"""Quick pictures of a skin or finished car on this computer (OpenGL), with the street mirrored in the paint."""
import math
import sys
import numpy as np
import moderngl
from PIL import Image

VS = """#version 330
uniform mat4 M; in vec3 p; in vec3 n; in vec4 c; out vec3 P; out vec3 N; out vec4 C;
void main(){ P=p; N=n; C=c; gl_Position=M*vec4(p,1.); }"""
FS = """#version 330
uniform vec3 eye; uniform int mode; in vec3 P; in vec3 N; in vec4 C; out vec4 o;
vec3 env(vec3 d){
  float h=d.z; float a=atan(d.y,d.x);
  vec3 sky=mix(vec3(.80,.90,1.0),vec3(.20,.42,.85),pow(clamp(h,0.,1.),.6))*1.25;
  float tree=.10+.05*sin(a*7.)+.035*sin(a*17.+1.)+.02*sin(a*41.);
  vec3 low=mix(vec3(.10,.15,.07),vec3(.20,.21,.20),smoothstep(-.02,-.10,h));
  low=mix(low,vec3(.13),smoothstep(-.1,-.9,h));
  return mix(low,sky,smoothstep(tree-.02,tree+.02,h));
}
vec3 tone(vec3 c){ c*=.62; return clamp((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14),0.,1.);}
void main(){
  vec3 n=normalize(N), v=normalize(eye-P); if(!gl_FrontFacing) n=-n;
  vec3 s=normalize(vec3(.45,.55,.75)); vec3 r=reflect(-v,n);
  float f=.045+.955*pow(1.-max(0.,dot(n,v)),5.);
  if(mode==1){ float z=sin(18.*(r.z*1.2+r.y*.3)); o=vec4(vec3(smoothstep(-.1,.1,z)),1.); return; }
  vec3 al=C.rgb*C.rgb; float gl=C.a;
  vec3 amb=mix(vec3(.30,.31,.28),vec3(.62,.72,.9),n.z*.5+.5);
  float ao=smoothstep(-.1,.5,P.z)*.6+.4;
  vec3 c=al*(max(0.,dot(n,s))*2.4+amb*ao);
  float refl=gl>.5?f*(gl>.9?1.:1.):f*.35;
  c+=env(r)*(gl>.9? f+.03: refl)*(r.z<0.?ao:1.);
  c+=vec3(1.,.96,.88)*pow(max(0.,dot(r,s)),900.)*6.*step(.5,gl);
  o=vec4(pow(tone(c),vec3(1./2.2)),1.);
}"""


def view(eye, at, fov, w, h):
    eye, at = np.array(eye, float), np.array(at, float)
    f = at - eye; f /= np.linalg.norm(f)
    s = np.cross(f, [0, 0, 1]); s /= np.linalg.norm(s)
    u = np.cross(s, f)
    V = np.eye(4); V[0, :3], V[1, :3], V[2, :3] = s, u, -f
    V[:3, 3] = -V[:3, :3] @ eye
    t = 1 / math.tan(math.radians(fov) / 2); n, fa = .05, 60
    p = np.zeros((4, 4)); p[0, 0] = t * h / w; p[1, 1] = t; p[2, 2] = (fa + n) / (n - fa); p[2, 3] = 2 * fa * n / (n - fa); p[3, 2] = -1
    return p @ V


class Stage:
    def __init__(s, w=900, h=520):
        s.w, s.h = w, h
        s.ctx = moderngl.create_standalone_context(backend="egl")
        s.prog = s.ctx.program(vertex_shader=VS, fragment_shader=FS)
        s.fbo = s.ctx.framebuffer([s.ctx.renderbuffer((w, h), 4, samples=4)], s.ctx.depth_renderbuffer((w, h), samples=4))
        s.out = s.ctx.framebuffer([s.ctx.renderbuffer((w, h), 4)])
        s.vaos = []

    def add(s, V, T, N, colour=(.5, .05, .06, 1.), mirror=True):
        C = np.broadcast_to(np.asarray(colour, np.float32), (len(V), 4)) if np.ndim(colour) == 1 else colour
        for m in ((1, -1) if mirror else (1,)):
            S = np.array([1, m, 1])
            d = np.concatenate([V * S, N * S, C], 1).astype("f4")
            t = T if m == 1 else T[:, ::-1]
            s.vaos.append(s.ctx.vertex_array(s.prog, [(s.ctx.buffer(d[t.ravel()].tobytes()), "3f 3f 4f", "p", "n", "c")]))

    def shot(s, eye, at=(0, 0, .65), fov=30, mode=0):
        s.fbo.use(); s.ctx.clear(.62, .72, .82); s.ctx.enable(moderngl.DEPTH_TEST)
        s.prog["M"].write(view(eye, at, fov, s.w, s.h).T.astype("f4").tobytes())
        if "eye" in s.prog: s.prog["eye"] = tuple(eye)
        if "mode" in s.prog: s.prog["mode"] = mode
        for v in s.vaos: v.render()
        s.ctx.copy_framebuffer(s.out, s.fbo)
        return Image.frombytes("RGB", (s.w, s.h), s.out.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM)


VIEWS = {"front34": (5.6, 4.2, 1.6), "rear34": (-5.6, 4.2, 1.7), "side": (0, 7.9, .9), "front": (6.6, .01, 1.0), "rear": (-6.6, .01, 1.0), "top": (.01, 1.2, 8.5)}


def sheet(st, path, modes=(0,), views=VIEWS):
    ims = [st.shot(VIEWS[v] if isinstance(v, str) else v, mode=m) for m in modes for v in views]
    k = 2 if len(ims) < 7 else 3
    r = (len(ims) + k - 1) // k
    im = Image.new("RGB", (st.w * k, st.h * r))
    for i, a in enumerate(ims): im.paste(a, (i % k * st.w, i // k * st.h))
    im.save(path)


if __name__ == "__main__":
    import kinds, shell
    c = getattr(kinds, sys.argv[1])
    V, T = shell.shell(c, 4)
    N = shell.normals(V, T)
    st = Stage(800, 440)
    st.add(V, T, N)
    sheet(st, sys.argv[2], (0, 1) if len(sys.argv) > 3 else (0,))
    print(len(T), V.min(0), V.max(0))
