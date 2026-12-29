import json,glob,os,struct,sys
from PIL import Image
import numpy as np
out='/home/claude/friendvale/Assets/_Friendvale/Art/Screens/Resources/Screens/';os.makedirs(out,exist_ok=True)
fs=sorted(glob.glob('thumb/*.png'));w,h,p=242,306,4;n=8;W=2048;rows=-(-len(fs)//n);H=rows*(h+2*p);H=(H+3)//4*4
s=Image.new('RGBA',(W,H),(0,0,0,0));pics=[]
for i,f in enumerate(fs):
    x,y=i%n*(w+2*p)+p,i//n*(h+2*p)+p;s.paste(Image.open(f),(x,y));pics.append(dict(id=os.path.basename(f)[:-4],u0=round(x/W,6),v0=round(y/H,6),u1=round((x+w)/W,6),v1=round((y+h)/H,6)))
# colour runs on past the edges, so shrinking never brings in black
a=np.asarray(s).astype(float);al=a[...,3:]/255;from PIL import ImageFilter
pre=Image.fromarray((a[...,:3]*al).astype('u1'));m=Image.fromarray((al[...,0]*255).astype('u1'));b1=np.asarray(pre.filter(ImageFilter.GaussianBlur(3))).astype(float);b2=np.asarray(m.filter(ImageFilter.GaussianBlur(3))).astype(float)[...,None]/255
rgb=np.where(al>.5,a[...,:3],b1/np.maximum(b2,.02));s=Image.fromarray(np.dstack([np.clip(rgb,0,255),a[...,3]]).astype('u1'),'RGBA');s.save(out+'clothes.png',optimize=True);json.dump(dict(pictures=pics),open(out+'clothes.json','w'),separators=(',',':'));print(len(fs),W,H)
j=json.load(open('sheet/sheet.json'));q=np.fromfile('sheet/sheet.raw','u1').reshape(j['h'],j['w']);Image.fromarray(q).save(out+'sheet.png',optimize=True);open(out+'sheet.json','w').write(json.dumps(j,separators=(',',':'),ensure_ascii=False))
Image.open('s_title.png').convert('RGB').resize((2048,916),Image.LANCZOS).save(out+'start.jpg',quality=92)
