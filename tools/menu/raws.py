import numpy as np;from PIL import Image
R='/home/claude/friendvale/Assets/_Friendvale/Art/Screens/Resources/Screens/'
import os,shutil;os.makedirs('raw',exist_ok=True)
def put(n,im,m='RGB'):
    a=np.asarray(im.convert(m));open(f'raw/{n}.raw','wb').write(np.int32([a.shape[1],a.shape[0]]).tobytes()+a.tobytes())
put('start',Image.open(R+'start.jpg'));put('clothes',Image.open('s_clothes.png'))
os.rename('raw/clothes.raw','raw/clothesbg.raw');put('clothes',Image.open(R+'clothes.png'),'RGBA')
for n in('menu','play','join'): put(n,Image.open(f's_{n}.png'))
D='/home/claude/friendvale/docs/pictures/'
for n,f in(('noon','town-street-noon'),('night','town-street-night')): put(n,Image.open(D+f+'.png').crop((0,74,1280,647)))
put('drive',Image.open('cars/car-chase.png').crop((0,100,1280,673)))
shutil.copy('sheet/sheet.raw','raw/sheet.raw')
