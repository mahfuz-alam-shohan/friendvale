"""Renders the game's own people over the game's own pictures, with the same camera, at the phone's size."""
import sys,copy,numpy as np,math
R='/home/claude/friendvale'; sys.path.insert(0,R+'/tools/people')
import types
_m=types.ModuleType('motions')
def _fq(q):
    x,y,z,w=np.moveaxis(q/np.linalg.norm(q,axis=-1,keepdims=True),-1,0)
    return np.stack([np.stack([1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],-1),np.stack([2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],-1),np.stack([2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)],-1)],-2)
_m.from_quat=_fq; sys.modules['motions']=_m
import dressed,stage,film,moderngl
from PIL import Image,ImageFilter
from dressed import skin
stage.GFS="#version 330\n"+stage.COMMON+"""
in vec3 w; uniform vec3 ground; uniform vec3 fog; uniform float lines; out vec4 o;
void main(){ float s=shadowAt(w+vec3(0,.01,0)); o=vec4((ground+fog+lines)*1e-9,(1.-s)*.42);} """
stage.VS=stage.VS; stage.FS=stage.FS
W,H=2412,1080
class Cast:
    def __init__(s): s.w=dressed.Wardrobe(R); s.films={}
    def person(s,g,look,name,t,place,turn,lift=0):
        k=f'{g}_{name}'; f=s.films.setdefault(k,film.load(f'/home/user/w/films/{k}.film')); fps,at,bones=f; i=min(len(at)-1,int(t*fps))
        q=copy.copy(s.w.dress(g,*look)); a=at[i].copy(); P,N=skin(q,film.matrices(np.zeros(3),bones[i],s.w.rest(g)))
        r=math.radians(turn); M=np.array([[math.cos(r),0,math.sin(r)],[0,1,0],[-math.sin(r),0,math.cos(r)]])
        q.Tskin=np.c_[q.Tskin[:,:3]@M.T,q.Tskin[:,3]]
        return q,P@M.T+np.array([place[0],lift,place[1]]),N@M.T
def compose(bg,people,eye,to,mood,out,fov=58,top=None,sun=None,shade=1.,gy=0.,zoom=1.,left=0):
    """bg: 1280x720 game picture. top: first row of the crop in the full picture (0..1356-1080)."""
    W=round(2412*zoom); fh=round(720*W/1280)
    st=stage.Stage(Cast.one.w,(W,fh))
    # own draw: transparent background
    st.gb.write(np.array([-80,gy,-80,-80,gy,80,80,gy,-80,80,gy,80],'f4').tobytes())
    old=st.ms.clear
    img=draw(st,people,eye,to,fov,mood,sun)
    b=Image.open(bg).convert('RGB').resize((W,fh),Image.LANCZOS).filter(ImageFilter.UnsharpMask(2.2,70 if zoom==1 else 0,2)).convert('RGBA')
    img=np.asarray(img).astype(float); a=img[...,3:]/255; rgb=img[...,:3]
    B=np.asarray(b).astype(float)[...,:3]
    # contact shade under the feet
    o=B*(1-a)+rgb   # premultiplied
    im=Image.fromarray(np.clip(o,0,255).astype('u1'))
    top=(fh-H)//2 if top is None else top
    im.crop((left,top,left+2412,top+H)).save(out); return im
def draw(st,people,eye,to,fov,mood,sun):
    c=st.c; ms=st.ms
    class F:  # clear to transparent
        def __init__(s,f): s.f=f
        def use(s): s.f.use()
        def clear(s,*a,**k): s.f.clear(0,0,0,0,depth=1.)
        def __getattr__(s,n): return getattr(s.f,n)
    real=c.copy_framebuffer
    keep={}
    orig=st.fb
    st.ms=F(ms)
    # patch copy to accept wrapper and grab alpha
    class C:
        def __getattr__(s,n): return getattr(c,n)
        def copy_framebuffer(s,a,b): real(a,b.f if isinstance(b,F) else b); keep['px']=np.frombuffer(orig.read(components=4),np.uint8).reshape(st.size[1],st.size[0],4)[::-1].copy()
        def enable_direct(s,x):   # people drawn after the ground: blend by cover
            c.enable(moderngl.BLEND); c.blend_func=(moderngl.SRC_ALPHA,moderngl.ONE_MINUS_SRC_ALPHA,moderngl.ONE,moderngl.ONE_MINUS_SRC_ALPHA)
            c.enable_direct(x)
        def disable_direct(s,x): c.disable_direct(x); c.disable(moderngl.BLEND)
    st.c=C(); st.draw(people,eye,to,fov,mood,sun=sun); return keep['px']
Cast.one=Cast()
