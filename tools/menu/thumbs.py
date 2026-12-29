from mock import *
import os,json
C=Cast.one
os.makedirs('thumb',exist_ok=True); st=stage.Stage(C.w,(363,459)); REAL=st.c
def thumb(g,look,lo,hi,name,turn=194):
    q=C.person(g,look,'idle',3.0,(0,0),turn); mid=(lo+hi)/2; h=hi-lo; d=6.; fov=2*math.degrees(math.atan(h/2/d)); ms=st.ms
    keepg=st.gb.read(); st.gb.write(np.full(12,-900,'f4').tobytes())
    px=draw(st,[q],np.array([0,mid,-d]),np.array([0,mid,0]),fov,'noon',(40,20)); st.c=REAL; st.ms=ms; st.gb.write(keepg)
    a=px[...,3:]/255.; rgb=np.where(a>0,px[...,:3]/np.maximum(a,1e-3),0); Image.fromarray(np.dstack([np.clip(rgb,0,255),px[...,3]]).astype('u1'),'RGBA').resize((242,306),Image.LANCZOS).save(f'thumb/{name}.png')
cat=C.w.cat
for f in os.listdir('thumb'): os.remove('thumb/'+f)
for k in cat['heads']: thumb(k['sex'],(k['id'],*(('blue_shirt','dark_trousers') if k['sex']=='m' else ('grey_tee','blue_jeans'))),*((1.44,1.88) if k['sex']=='m' else (1.36,1.78)),k['id'],190)
for k in cat['tops']: thumb(k['sex'],(('m03' if k['sex']=='m' else 'f04'),k['id'],'dark_trousers' if k['sex']=='m' else 'black_trousers'),*((.86,1.56) if k['sex']=='m' else (.80,1.47)),f"{k['id']}_{k['sex']}")
for k in cat['bottoms']: thumb(k['sex'],(('m03','red_henley') if k['sex']=='m' else ('f04','green_tee'))+(k['id'],),-.02,.98 if k['sex']=='m' else .93,f"{k['id']}_{k['sex']}")
