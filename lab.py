import json,urllib.request,io,os,concurrent.futures as cf
from PIL import Image,ImageDraw
import time
T0=time.time()
UA={"User-Agent":"friendvale-ci/1.0"}
def get(u,t=12):
    return urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=t).read()
os.makedirs('out',exist_ok=True)
def sheet(items,name,cols=10,w=150):
    def th(i):
        try: return Image.open(io.BytesIO(get(i[1]))).convert('RGBA')
        except Exception as e: return Image.new('RGBA',(w,w),(255,0,0,255))
    with cf.ThreadPoolExecutor(32) as ex: ims=list(ex.map(th,items))
    n=(len(items)+cols-1)//cols
    s=Image.new('RGB',(cols*w,n*(w+14)),(60,60,60)); d=ImageDraw.Draw(s)
    for k,(im,it) in enumerate(zip(ims,items)):
        im.thumbnail((w,w)); x,y=k%cols*w,k//cols*(w+14)
        s.paste(im,(x,y),im); d.text((x+2,y+w),it[0][:26],fill=(255,255,255))
    s.save('out/'+name+'.jpg',quality=80); print(name,len(items),time.time()-T0,flush=True)
for t in ('textures','models'):
    a=json.loads(get(f'https://api.polyhaven.com/assets?t={t}',60))
    json.dump({k:{'c':v.get('categories'),'t':v.get('tags'),'p':v.get('polycount')} for k,v in a.items()},open(f'out/ph_{t}.json','w'))
    def url(k): return f'https://cdn.polyhaven.com/asset_img/thumbs/{k}.png?width=150&height=150'
    if t=='models':
        ks=[k for k,v in a.items() if set(v['categories'])&{'nature','plants','trees','rocks','ground cover','flowers','shrubs','grass','outdoor','street','structures','buildings'} or 'outdoor' in v.get('tags',[])]
        for i in range(0,len(ks),100): sheet([(k,url(k)) for k in ks[i:i+100]],f'ph_models_{i//100}')
    else:
        want={'grass':['grass','lawn'],'roof':['roof','shingle'],'wall':['plaster','stucco','siding'],'brick':['brick'],'pave':['pavement','paving','sidewalk','asphalt','cobble'],'wood':['plank','wood'],'ground':['forest','leaves','ground','soil','gravel'],'bark':['bark'],'stone':['stone','rock']}
        for n,ws in want.items():
            ks=[k for k in a if any(w in k or w in ' '.join(a[k]['tags']) for w in ws)][:100]
            sheet([(k,url(k)) for k in ks],'ph_'+n)
for q in ('grass','roofing tiles','paving stones','plaster','wood siding','facade','bark','leaf','ground','foliage','painted wood','concrete','decal'):
    try:
        j=json.loads(get('https://ambientcg.com/api/v2/full_json?limit=60&sort=Popular&include=imageData&q='+q.replace(' ','+'),40))
        it=[]
        for f in j['foundAssets']:
            p=f.get('previewImage') or {}
            it.append((f['assetId'],p.get('128-JPG-242424') or next(iter(p.values()),'')))
        sheet(it,'acg_'+q.replace(' ','_'))
    except Exception as e: print(q,e)
