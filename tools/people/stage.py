"""Draws people here, without Unity, with the same light and the same sums as the game's Person shader. For pictures and videos."""
import moderngl, numpy as np, math, os
from PIL import Image
import dressed
def lin(c): c = np.asarray(c, float); return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def sun_dir(x, y): x, y = math.radians(x), math.radians(y); return -np.array([math.cos(x) * math.sin(y), -math.sin(x), math.cos(x) * math.cos(y)])
MOODS = {   # the same numbers as SkyMood.MoodFor
 "morning": dict(sun=(1., .87, .68), power=2.9, ang=(24, -70), sky=(.76, .79, .86), hor=(.76, .72, .68), gnd=(.5, .48, .4), fog=(.92, .87, .78), grade=(1.03, 1., .94, .8), sat=.8),
 "noon": dict(sun=(1., .955, .87), power=2., ang=(52, -35), sky=(.78, .83, .9), hor=(.74, .76, .76), gnd=(.52, .53, .45), fog=(.76, .87, .95), grade=(1.01, 1., .97, .6), sat=.8),
 "evening": dict(sun=(1., .77, .57), power=2.9, ang=(21, 115), sky=(.74, .74, .86), hor=(.82, .71, .68), gnd=(.54, .47, .42), fog=(.95, .76, .62), grade=(1.05, .985, .95, .82), sat=.8),
 "night": dict(sun=(.62, .76, 1.), power=.85, ang=(42, 150), sky=(.46, .54, .72), hor=(.42, .49, .66), gnd=(.28, .32, .4), fog=(.2, .28, .44), grade=(.8, .97, 1.24, 1.05), sat=.58)}
COMMON = """
uniform vec3 sunCol, sunDir, sky, hor, gnd, eye; uniform vec4 grade; uniform float sat; uniform sampler2DShadow shadowMap; uniform mat4 shadowVP;
vec3 ambient(vec3 n){ return n.y>=0.? mix(hor,sky,n.y): mix(hor,gnd,-n.y); }
vec3 tone(vec3 c){ c*=grade.a; c=clamp((c*(2.51*c+.03))/(c*(2.43*c+.59)+.14),0.,1.); float l=dot(c,vec3(.2126,.7152,.0722)); return mix(vec3(l),c,sat)*grade.rgb; }
float shadowAt(vec3 w){ vec4 s=shadowVP*vec4(w,1.); vec3 p=s.xyz*.5+.5; float r=0.; for(int i=-1;i<2;i++)for(int j=-1;j<2;j++) r+=texture(shadowMap, vec3(p.xy+vec2(i,j)/2048., p.z-.0003)); return r/9.; }
vec3 srgb(vec3 c){ return pow(clamp(c,0.,1.),vec3(1./2.2)); }
"""
VS = """#version 330
in vec3 pos; in vec3 nrm; in vec4 tng; in vec4 uv; in vec4 tint; uniform mat4 vp; out vec3 w; out vec3 n; out vec4 t; out vec4 u; out vec4 c;
void main(){ w=pos; n=nrm; t=tng; u=uv; c=tint; gl_Position=vp*vec4(pos,1.); }"""
FS = "#version 330\n" + COMMON + """
in vec3 w; in vec3 n; in vec4 t; in vec4 u; in vec4 c; uniform sampler2DArray color; uniform sampler2DArray surface; uniform float detail; out vec4 o;
void main(){
  float layer=floor(u.z+.5); vec4 a=texture(color,vec3(u.xy,layer)); float hair=step(2.5,layer);
  float cover=mix(1.,clamp(a.a*1.3-.05,0.,1.),hair); if(cover<.02) discard;
  vec3 s=texture(surface,vec3(u.xy,min(layer,2.))).rgb; s=mix(s,vec3(.5,.5,.10),hair);
  vec3 g=normalize(n)*(gl_FrontFacing?1.:mix(1.,-1.,hair)); vec3 T=normalize(t.xyz); vec3 B=cross(g,T)*t.w; vec2 k=(s.rg*2.-1.)*detail;
  vec3 N=normalize(T*k.x+B*k.y+g*sqrt(max(.05,1.-dot(k,k)))); vec3 V=normalize(eye-w); float ao=c.a, skin=u.w;
  float sh=shadowAt(w+g*.006); float nl=dot(N,sunDir); float direct=clamp(nl,0.,1.);
  vec3 soft=clamp((vec3(nl)+vec3(.22,.143,.111))/vec3(1.22,1.143,1.111),0.,1.);               // light creeps round skin, red the furthest
  vec3 lit=mix(vec3(direct),soft*soft*.35+soft*.65,skin)*min(1.,ao*1.5)*sh;
  vec3 al=a.rgb*c.rgb; vec3 col=al*(sunCol*lit+ambient(N)*ao*(1.+skin*1.4*clamp(1.-a.g*4.,0.,1.)));
  vec3 H=normalize(sunDir+V); float gloss=s.b; float pw=exp2(3.+gloss*5.); float sp=pow(clamp(dot(N,H),0.,1.),pw)*direct*sh;
  float fr=pow(1.-clamp(dot(N,V),0.,1.),4.); col+=sunCol*sp*mix(.03+gloss*gloss*.6,.044+gloss*.30,skin)+ambient(reflect(-V,N))*fr*(.05+gloss*.22)*ao;
  o=vec4(srgb(tone(col)),cover); }"""
GVS = """#version 330
in vec3 pos; uniform mat4 vp; out vec3 w; void main(){ w=pos; gl_Position=vp*vec4(pos,1.);}"""
GFS = "#version 330\n" + COMMON + """
in vec3 w; uniform vec3 ground; uniform vec3 fog; uniform float lines; out vec4 o;
void main(){ vec2 q=fract(w.xz/ .5); vec2 e=fwidth(w.xz/.5); vec3 fn=normalize(cross(dFdx(w),dFdy(w))); if(dot(fn,eye-w)<0.)fn=-fn; float l=lines*(1.-min(min(q.x,1.-q.x)/e.x,min(q.y,1.-q.y)/e.y)); vec3 al=ground*(1.-.18*clamp(l,0.,1.));
 vec3 c=al*(sunCol*max(0.,dot(fn,sunDir))*shadowAt(w+fn*.01)+ambient(fn)); float f=smoothstep(12.,60.,distance(w,eye)); o=vec4(srgb(mix(tone(c),fog,f)),1.); }"""
SVS = """#version 330
in vec3 pos; uniform mat4 vp; void main(){ gl_Position=vp*vec4(pos,1.);}"""
def look(eye, to, up=(0, 1, 0)):
    f = np.subtract(to, eye); f = f / np.linalg.norm(f); r = np.cross(up, f); r /= np.linalg.norm(r); u = np.cross(f, r); M = np.eye(4); M[0, :3], M[1, :3], M[2, :3] = r, u, f; M[:3, 3] = -M[:3, :3] @ np.array(eye, float); return M
def persp(fov, asp, n=.05, f=200):
    t = 1 / math.tan(math.radians(fov) / 2); return np.array([[t / asp, 0, 0, 0], [0, t, 0, 0], [0, 0, (f + n) / (f - n), -2 * f * n / (f - n)], [0, 0, 1, 0]])
def ortho(w, n, f): return np.array([[1 / w, 0, 0, 0], [0, 1 / w, 0, 0], [0, 0, 2 / (f - n), -(f + n) / (f - n)], [0, 0, 0, 1.]])
def box(lo, hi):
    if lo is None: return np.asarray(hi, "f4").tobytes()          # corners of ready triangles
    x, y, z = np.array([lo, hi], float).T; c = np.array([[x[i & 1], y[i >> 1 & 1], z[i >> 2]] for i in range(8)]); return c[[0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 3, 7, 1, 7, 5]].astype("f4").tobytes()
class Stage:
    def __init__(s, ward, size=(960, 540), ss=1):
        s.w, s.size = ward, size; c = s.c = moderngl.create_standalone_context(backend="egl"); s.p = c.program(vertex_shader=VS, fragment_shader=FS); s.g = c.program(vertex_shader=GVS, fragment_shader=GFS); s.sp = c.program(vertex_shader=SVS, fragment_shader="#version 330\nvoid main(){}")
        s.ms = c.framebuffer([c.renderbuffer(size, 4, samples=4)], c.depth_renderbuffer(size, samples=4)); s.fb = c.framebuffer([c.renderbuffer(size, 4)])
        s.sd = c.depth_texture((2048, 2048)); s.sd.compare_func = "<="; s.sd.repeat_x = s.sd.repeat_y = False; s.sf = c.framebuffer(depth_attachment=s.sd); s.tex = {}; g = 80.
        s.gb = c.buffer(np.array([-g, 0, -g, -g, 0, g, g, 0, -g, g, 0, g], "f4")); s.gv = c.vertex_array(s.g, [(s.gb, "3f", "pos")]); s.detail = 1.
    def sheets(s, q):
        k = tuple(q.sheets)
        if k in s.tex: return s.tex[k]
        D = s.w.dir + "/Sheets/"; op = lambda f, m: np.asarray(Image.open(D + f).convert(m).transpose(Image.FLIP_TOP_BOTTOM)) if os.path.exists(D + f) else np.zeros((1024, 1024, 4 if m == "RGBA" else 3), np.uint8)
        col = np.stack([op(k[0] + "_color.jpg", "RGBA"), op(k[1] + "_color.jpg", "RGBA"), op(k[2] + "_color.jpg", "RGBA"), op(k[3] + "_hair.png", "RGBA")]); srf = np.stack([op(k[i] + "_surface.jpg", "RGB") for i in range(3)])
        c = lin(col[..., :3] / 255.); col = np.concatenate([c, col[..., 3:] / 255.], -1).astype("f2"); a = s.c.texture_array((1024, 1024, 4), 4, col.tobytes(), dtype="f2"); b = s.c.texture_array((1024, 1024, 3), 3, srf.tobytes())
        for t in (a, b): t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 4
        s.tex[k] = (a, b); return a, b
    def draw(s, people, eye, to, fov=35, mood="noon", ground=(.40, .39, .36), lines=1., sun=None, boxes=(), over=None):
        """people: list of (dressed, places, normals). Returns a picture."""
        c, m = s.c, MOODS[mood]; d = sun_dir(*(sun or m["ang"])); mid = np.mean([P.mean(0) for _, P, _ in people], 0); mid[1] = .9; R = max(3., max(np.abs(P - mid).max() for _, P, _ in people) + .6)
        SV = ortho(R, .1, 40) @ look(mid + d * 20, mid); VP = persp(fov, s.size[0] / s.size[1]) @ look(eye, to); arr = []
        for q, P, N in people:
            Tn = getattr(q, "Tskin", None); Tn = q.Tn if Tn is None else Tn
            v = np.c_[P, N, Tn, q.UV, q.slice, q.skin, q.tint, q.ao].astype("f4"); vb = c.buffer(v.tobytes()); ib = c.buffer(q.T.astype("u4").tobytes()); arr.append((q, vb, ib))
        s.sf.use(); s.sf.clear(depth=1.); c.enable(moderngl.DEPTH_TEST); c.disable(moderngl.CULL_FACE); s.sp["vp"].write(SV.T.astype("f4").tobytes())
        for lo, hi, _ in boxes: bb = c.buffer(box(lo, hi)); va = c.vertex_array(s.sp, [(bb, "3f", "pos")]); va.render(); va.release(); bb.release()
        for q, vb, ib in arr: va = c.vertex_array(s.sp, [(vb, "3f 13x4".replace("13x4", "15x4"), "pos")], ib); va.render(); va.release()
        s.ms.use(); f = np.array(m["fog"]); s.ms.clear(*f, 1., depth=1.)
        for p in (s.p, s.g):
            u = lambda n, v: p[n].write(np.asarray(v, "f4").tobytes()) if n in p else None
            u("vp", VP.T); u("shadowVP", SV.T); u("sunCol", lin(m["sun"]) * m["power"]); u("sunDir", d); u("sky", lin(m["sky"])); u("hor", lin(m["hor"])); u("gnd", lin(m["gnd"])); u("eye", eye); u("grade", m["grade"]); u("sat", m["sat"]); p["shadowMap"] = 2
        s.sd.use(2); s.g["ground"].write(np.asarray(ground, "f4").tobytes()); s.g["fog"].write(lin(f).astype("f4").tobytes()); s.g["lines"] = lines; s.gv.render(moderngl.TRIANGLE_STRIP)
        for lo, hi, colour in boxes:   # simple blocks: benches, steps
            s.g["ground"].write(np.asarray(colour, "f4").tobytes()); s.g["lines"] = 0.; bb = c.buffer(box(lo, hi)); va = c.vertex_array(s.g, [(bb, "3f", "pos")]); va.render(); va.release(); bb.release()
        s.p["color"] = 0; s.p["surface"] = 1; s.p["detail"] = s.detail; c.enable_direct(0x809E)   # soft hair edges through MSAA
        for q, vb, ib in arr:
            a, b = s.sheets(q); a.use(0); b.use(1); va = c.vertex_array(s.p, [(vb, "3f 3f 4f 4f 4f", "pos", "nrm", "tng", "uv", "tint")], ib); va.render(); va.release(); vb.release(); ib.release()
        c.disable_direct(0x809E)
        if over: over(s, VP, SV, d, m, eye)       # what lies on top: mayonnaise (mayo_look.py)
        c.copy_framebuffer(s.fb, s.ms); return np.frombuffer(s.fb.read(components=3), np.uint8).reshape(s.size[1], s.size[0], 3)[::-1]
def video(frames, path, fps=30):
    import subprocess; h, w = frames[0].shape[:2]; p = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-r", str(fps), "-i", "-", "-c:v", "libx264", "-crf", "20", "-pix_fmt", "yuv420p", "-movflags", "+faststart", path], stdin=subprocess.PIPE)
    for f in frames: p.stdin.write(np.ascontiguousarray(f).tobytes())
    p.stdin.close(); p.wait()
