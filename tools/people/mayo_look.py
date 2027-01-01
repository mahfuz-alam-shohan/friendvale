"""Draws the mayonnaise on people and ground without Unity, with the sums of Mayo.shader and Mayo.cs. usage: mayo_look.py <repo> <films> <out.jpg>"""
import sys, numpy as np, moderngl, film, stage, dressed
from PIL import Image
VS = """#version 330
in vec3 pos; in vec3 nrm; in vec3 tan_; in vec2 uv; in vec4 st; uniform mat4 vp; uniform vec3 sunDir, eye; out vec4 u; out vec3 L; out vec4 H; out vec4 s; out vec3 w; flat out vec2 cell;
void main(){ w=pos; gl_Position=vp*vec4(pos,1.); gl_Position.z-=.0004*gl_Position.w; vec3 n=normalize(nrm), t=normalize(tan_), b=cross(n,t), v=normalize(eye-pos), h=normalize(sunDir+v);
 L=vec3(dot(sunDir,t),dot(sunDir,b),dot(sunDir,n)); u=vec4(uv,uv+L.xy*((.016+.02*st.z)/max(.45,L.z))); H=vec4(dot(h,t),dot(h,b),dot(h,n),.75+.25*n.y); s=st; float c=floor(st.w*3.+.5), r=floor(c*.5); cell=vec2(c-r*2.,1.-r); }"""
FS = "#version 330\n" + stage.COMMON + """
in vec4 u; in vec3 L; in vec4 H; in vec4 s; in vec3 w; flat in vec2 cell; uniform sampler2D sheet; out vec4 o;
void main(){ vec4 at=(clamp(u,.008,.992)+cell.xyxy)*.5; vec4 a=texture(sheet,at.xy); float thrown=texture(sheet,at.zw).a; vec2 k=a.rg*2.-1.; float up=sqrt(clamp(1.-dot(k,k),0.,1.)); vec3 N=vec3(k,up);
 float cover=a.a*clamp((a.b+.06)*5.+s.x*6.-5.,0.,1.), to=dot(N,L), sh=shadowAt(w+vec3(0,.02,0)), shine=clamp(dot(N,H.xyz),0.,1.);
 vec3 soft=clamp(to*vec3(.60,.64,.74)+vec3(.40,.36,.26),0.,1.)*sh; vec3 amb=mix(hor,sky,up);
 vec3 c=vec3(.95,.79,.42)*(sunCol*soft*.82+amb*vec3(1.42,1.03,.82)*H.w*(.48+.52*a.b)); shine=pow(shine,8.); float wide=shine; shine=pow(shine,4.); c+=sunCol*((.05*wide+.28*shine)*s.y*sh);
 float shade=thrown*s.z*s.x*(1.-cover); vec3 q=srgb(tone(c)); o=vec4(q*cover,cover+shade*.5); }"""
def quads(splats):
    out = []
    for at, n, size, shape, turn, st in splats:
        n = np.array(n, float); t = np.cross(n, [np.sin(turn), .001, np.cos(turn)]); t /= np.linalg.norm(t); b = np.cross(n, t); at = np.array(at, float); c = [(-1, -1), (-1, 1), (1, 1), (1, -1)]
        v = [np.r_[at + size * (x * t + y * b), n, t, (x + 1) / 2, (y + 1) / 2, st[0], st[1], st[2], shape / 3] for x, y in c]; out += [v[0], v[1], v[2], v[0], v[2], v[3]]
    return out
def limb(b): return 5 if 25 <= b < 29 else 6 if b >= 29 else 1 if b == 12 else 2 if b == 19 else 3 if 12 < b < 18 else 4 if 19 < b < 25 else 0
def apart(a, b): p, q = sorted((limb(a), limb(b))); return p != q and (p != 0 or q in (3, 4)) and (p, q) not in ((1, 3), (2, 4))
def stain(q, P, N, at, way, size, shape, roll, sag=0.):
    """The same cut as Mayo.Smear, out of the finest mesh."""
    at, way = np.array(at, float), np.array(way, float); way /= np.linalg.norm(way); o = at - way * .6; A, B, C = (P[q.T[:, i]] for i in range(3)); e1, e2 = B - A, C - A; h = np.cross(way, e2); d = (e1 * h).sum(1); d[abs(d) < 1e-9] = 1e9; s = o - A; u = (s * h).sum(1) / d; k = np.cross(s, e1); v = (k @ way) / d; f = (e2 * k).sum(1) / d
    f[(u < 0) | (v < 0) | (u + v > 1) | (f < 0)] = 9; i = f.argmin(); assert f[i] < 2, "past"; spot = o + way * f[i]; n = np.cross(e1[i], e2[i]); n /= np.linalg.norm(n); side = np.cross(n, [0, 1, 0]); side /= np.linalg.norm(side); x = np.cos(roll) * side + np.sin(roll) * np.cross(n, side); y = np.cross(n, x); out = []; low = np.cross(n, side); low *= -np.sign(low[1] or 1); sag *= np.clip(-low[1] * 1.6 - .6, 0, 1)
    most = np.take_along_axis(q.B, q.W.argmax(1)[:, None], 1)[:, 0]; part = np.searchsorted([p[3] for p in q.parts], np.arange(len(P)), 'right'); fn = np.cross(e1, e2); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1, keepdims=True)); near = np.minimum.reduce([np.linalg.norm(X - spot, axis=1) for X in (A, B, C)]) < size * (1.45 + .5 * sag)
    keep = [t for t in q.T[near & (fn @ n > -.1)] if not (part[t[0]] != part[q.T[i, 0]] or most[t[0]] in (7, 8) or apart(most[q.T[i, 0]], most[t[0]]))]
    ups, fill = even(P, N, np.unique(keep), n)
    for tri in keep:
        for c in tri:
            m = ups[c]; t = x - m * (x @ m); d, thick = sagged(P[c] - spot, low, side, size, sag); out.append(np.r_[P[c] + m * (.004 + thick + fill[c]), m, t, d @ x / (2 * size) + .5, d @ y / (2 * size) + .5, 1, 1, .62, shape / 3])
    return out
def even(P, N, of, up):
    """One skin over a shirt's edges and buttons (Mayo.Even)."""
    ups, fill = {}, {}
    for c in of:
        d = P[of] - P[c]; high = d @ up; w = np.clip(1 - ((d * d).sum(1) - high ** 2) / .035 ** 2, 0, 1) ** 2 * (abs(high) <= .04); v = w @ N[of]; ups[c] = v / np.linalg.norm(v); fill[c] = max(0, w @ np.clip(high, -.02, .02)) / w.sum()
    return ups, fill
def sagged(d, low, side, size, sag):
    """It hangs on the body's own shape with some thickness, and its middle creeps down as a tongue (Mayo.Sag)."""
    down, wide = d @ low, d @ side / size
    if down > 0: d = d - low * (down * (1 - 1 / (1 + sag * np.exp(-5 * wide * wide))))
    r = min(1, d @ d / (size * size * .55)); return d, size * .11 * (1 - r) ** 2
def patch(q,P,at,way,size,shape,roll,sag=1.,nx=10,ny=12):
    """A net of its own over a face (Mayo.Coats); nx 4, ny 5 for a drop."""
    at,way=np.array(at,float),np.array(way,float); way/=np.linalg.norm(way); o=at-way*.6; A,B,C=(P[q.T[:,i]] for i in range(3)); e1,e2=B-A,C-A; h=np.cross(way,e2); d=(e1*h).sum(1); d[abs(d)<1e-9]=1e9; s=o-A; u=(s*h).sum(1)/d; k=np.cross(s,e1); v=(k@way)/d; fr=(e2*k).sum(1)/d
    fr[(u<0)|(v<0)|(u+v>1)|(fr<0)]=9; i=fr.argmin(); spot=o+way*fr[i]; part=np.searchsorted([p[3] for p in q.parts],np.arange(len(P)),'right');
    near=np.linalg.norm((A+B+C)/3-spot,axis=1)<max(size*1.9,.045); T=q.T[near&(part[q.T[:,0]]==part[q.T[i,0]])]
    fn=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); c=(P[T].mean(1)-spot); mid=P[part==part[q.T[i,0]]].mean(0); fn=fn*np.sign(((P[T].mean(1)-mid)*fn).sum(1))[:,None];      # out is away from the middle of the head, whatever was met
    w=(np.linalg.norm(c,axis=1)<max(size,.03)); w&=(fn@-way>0)
    if not w.any(): return []
    n=fn[w].sum(0); n/=np.linalg.norm(n)      # the face's own slope around there
    side=np.cross(n,[0,1,0]); side/=np.linalg.norm(side); low=np.cross(n,side); low*=-np.sign(low[1]); x=np.cos(roll)*side+np.sin(roll)*np.cross(n,side); y=np.cross(n,x)
    X=np.linspace(-1.02,1.02,nx)*size; Y=np.linspace(-1.02,1.02+.45*sag,ny)*size; H=np.full((ny,nx),-9.); dx,dy=X[1]-X[0],Y[1]-Y[0]; Q=np.stack([(P-spot)@side,(P-spot)@low,(P-spot)@n],-1)
    for t in T:
        a,b,c=Q[t]; lo=np.minimum(np.minimum(a,b),c); hi=np.maximum(np.maximum(a,b),c)
        for p in (a,b,c):
            g,r=int(round((p[0]-X[0])/dx)),int(round((p[1]-Y[0])/dy))
            if 0<=g<nx and 0<=r<ny: H[r,g]=max(H[r,g],p[2]-.002)
        for r in range(max(0,int(np.ceil((lo[1]-Y[0])/dy))),min(ny,int((hi[1]-Y[0])/dy)+1)):
            for g in range(max(0,int(np.ceil((lo[0]-X[0])/dx))),min(nx,int((hi[0]-X[0])/dx)+1)):
                D=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
                if abs(D)<1e-12: continue
                l=((b[1]-c[1])*(X[g]-c[0])+(c[0]-b[0])*(Y[r]-c[1]))/D; m=((c[1]-a[1])*(X[g]-c[0])+(a[0]-c[0])*(Y[r]-c[1]))/D
                if l>=-.001 and m>=-.001 and l+m<=1.001: H[r,g]=max(H[r,g],l*a[2]+m*b[2]+(1-l-m)*c[2])
    ok=H>-size*1.1; out=[]; S=H.copy()
    for r in range(ny):
        for g in range(nx):
            if ok[r,g]: z=[(r2,g2) for r2 in (r-1,r,r+1) for g2 in (g-1,g,g+1) if 0<=r2<ny and 0<=g2<nx and ok[r2,g2]]; S[r,g]=max(H[r,g],np.mean([H[k] for k in z]))
    V=spot+X[None,:,None]*side+Y[:,None,None]*low+S[...,None]*n; G=lambda r,g,r0,g0:V[r,g] if 0<=r<ny and 0<=g<nx and ok[r,g] else V[r0,g0]
    U=np.zeros_like(V)
    for r in range(ny):
        for g in range(nx): U[r,g]=np.cross(G(r,g+1,r,g)-G(r,g-1,r,g),G(r+1,g,r,g)-G(r-1,g,r,g)); U[r,g]*=np.sign(U[r,g]@n) or 1; U[r,g]/=np.linalg.norm(U[r,g])+1e-12
    for r in range(ny-1):
        for g in range(nx-1):
            for tri in (((r,g),(r+1,g),(r+1,g+1)),((r,g),(r+1,g+1),(r,g+1))):
                if not all(ok[k] for k in tri): continue
                for k in tri: m=U[k]; t=x-m*(x@m); d,th=sagged(V[k]-spot,low,side,size,sag); out.append(np.r_[V[k]+m*(.002+th),m,t/np.linalg.norm(t),d@x/(2*size)+.5,d@y/(2*size)+.5,1,1,.62,shape/3])
    return out
def pen(repo, rows):
    sheet = np.asarray(Image.open(repo + "/Assets/_Friendvale/Art/Effects/Resources/Effects/mayo.png").transpose(Image.FLIP_TOP_BOTTOM))
    def over(s, VP, SV, d, m, eye):
        c = s.c
        if not hasattr(s, "mayo"): s.mayo = c.program(vertex_shader=VS, fragment_shader=FS); t = s.mayo_t = c.texture((512, 512), 4, sheet.tobytes()); t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 4
        p = s.mayo; u = lambda n, v: p[n].write(np.asarray(v, "f4").tobytes()) if n in p else None
        u("vp", VP.T); u("shadowVP", SV.T); u("sunCol", stage.lin(m["sun"]) * m["power"]); u("sunDir", d); u("sky", stage.lin(m["sky"])); u("hor", stage.lin(m["hor"])); u("gnd", stage.lin(m["gnd"])); u("eye", eye); u("grade", m["grade"]); u("sat", m["sat"]); p["shadowMap"] = 2; p["sheet"] = 3; s.sd.use(2); s.mayo_t.use(3)
        b = c.buffer(np.array(rows(eye) if callable(rows) else rows, "f4").tobytes()); va = c.vertex_array(p, [(b, "3f 3f 3f 2f 4f", "pos", "nrm", "tan_", "uv", "st")]); c.enable(moderngl.BLEND); c.blend_func = moderngl.ONE, moderngl.ONE_MINUS_SRC_ALPHA; s.ms.depth_mask = False; va.render(); s.ms.depth_mask = True; c.disable(moderngl.BLEND); va.release(); b.release()
    return over
if __name__ == "__main__":
    repo, d, out = sys.argv[1:4]; F = film.Film(repo, (1100, 1400)); f = film.load(d + "/m_idle.film"); g = film.load(d + "/f_idle.film"); r = np.random.default_rng(4)
    who = F.people([(f, "m", ("m02", "blue_shirt", "indigo_jeans"), np.zeros(3)), (g, "f", ("f04", "green_tee", "sky_jeans"), np.array([.75, 0, -.35]))], 3.)
    rows = []; q, P, N = who[0]
    for at, way, size, sh in (((-.03, 1.32, 0), (.1, -.1, -1), .15, 0), ((.13, 1.05, 0), (-.2, 0, -1), .09, 2), ((-.1, .75, 0), (0, 0, -1), .08, 1), ((.03, 1.62, .0), (-.1, 0, -1), .055, 0)): rows += stain(q, P, N, at, way, size, sh, r.uniform(0, 6), 1.)
    q, P, N = who[1]; rows += stain(q, P, N, (.78, 1.15, -.3), (.3, 0, -1), .085, 1, 1., 1.)
    fresh = (1, 1, 1); S = [((.05, .006, .62), (0, 1, 0), .30, 0, 1., fresh), ((-.45, .006, .45), (0, 1, 0), .2, 2, 2., fresh), ((.62, .006, .95), (0, 1, 0), .17, 1, 3., fresh)]
    S += [((r.uniform(-1, 1), .006, r.uniform(.3, 1.6)), (0, 1, 0), r.uniform(.025, .1), int(r.integers(0, 4)), r.uniform(0, 6), fresh) for _ in range(14)]
    def all_(eye):
        fly = []
        for _ in range(11): p = np.array([r.uniform(-.5, .4), r.uniform(.9, 1.7), r.uniform(.2, .8)]); z = eye - p; fly.append((p, z / np.linalg.norm(z), r.uniform(.014, .034), 3, r.uniform(0, 6), (1, 1, 0)))
        return quads(S) + rows + quads(fly)
    if len(sys.argv) > 5:       # the face, close
        Image.fromarray(F.st.draw(who, np.array([.38, 1.68, 1.0]), (0, 1.5, .05), 34, mood=sys.argv[4], over=pen(repo, all_), sun=(48, -150))).save(sys.argv[5], quality=92)
    Image.fromarray(F.st.draw(who, np.array([.55, 1.95, 3.5]), (.16, .72, .25), 38, mood=sys.argv[4] if len(sys.argv) > 4 else "noon", over=pen(repo, all_), sun=(48, -150))).save(out, quality=92)
