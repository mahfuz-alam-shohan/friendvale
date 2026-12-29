from mock import *
import os
C=Cast.one
def frame(E0,L):
    E0=np.array(E0,float);T=np.array(L,float)-E0;f=np.array([T[0],0,T[2]]);f/=np.linalg.norm(f);r=np.array([f[2],0,-f[0]])
    return T,(lambda d,s:((f*d+r*s)[0],(f*d+r*s)[2])),math.degrees(math.atan2(-f[0],-f[2]))
eye=np.array([0,1.7,0.])
# the clothes as small pictures
os.makedirs('thumb',exist_ok=True); st=stage.Stage(C.w,(330,390))
def thumb(g,look,lo,hi,name,turn=194):
    q=C.person(g,look,'idle',3.0,(0,0),turn); mid=(lo+hi)/2; h=hi-lo; d=6.; fov=2*math.degrees(math.atan(h/2/d)); c=st.c; ms=st.ms
    keepg=st.gb.read(); st.gb.write(np.full(12,-900,'f4').tobytes())
    px=draw(st,[q],np.array([0,mid,-d]),np.array([0,mid,0]),fov,'noon',(40,20)); st.c=c.__self__ if hasattr(c,'__self__') else REAL; st.ms=ms; st.gb.write(keepg)
    a=px[...,3:]/255.; rgb=np.where(a>0,px[...,:3]/np.maximum(a,1e-3),0); Image.fromarray(np.dstack([np.clip(rgb,0,255),px[...,3]]).astype('u1'),'RGBA').save(f'thumb/{name}.png')
REAL=st.c
for t in ('denim_jacket','panjabi','blue_shirt','track_jacket','red_henley','hoodie','blazer','striped_polo'): thumb('m',('m03',t,'dark_trousers'),.88,1.58,'top_'+t)
for h in ('m01','m02','m03','m04'): thumb('m',(h,'blue_shirt','dark_trousers'),1.42,1.88,'head_'+h,190)
for b in ('light_jeans','white_salwar','dark_trousers','blue_jeans','indigo_jeans','khaki_shorts','chinos'): thumb('m',('m03','red_henley',b),.0,.98,'bottom_'+b)
for h in ('f01','f02','f03','f04'): thumb('f',(h,'grey_tee','blue_jeans'),1.34,1.78,'head_'+h,190)
