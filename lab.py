import json,urllib.request,io,os,zipfile,time,concurrent.futures as cf
from PIL import Image
T0=time.time()
UA={"User-Agent":"friendvale-ci/1.0"}
def get(u,t=60):
    for k in range(3):
        try: return urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=t).read()
        except Exception as e: err=e; time.sleep(1+k)
    raise err
def save(data,path,mode='RGB',size=1024):
    os.makedirs(os.path.dirname(path),exist_ok=True)
    im=Image.open(io.BytesIO(data)); im=im.convert(mode)
    if max(im.size)>size: im=im.resize((size,int(size*im.height/im.width)),Image.LANCZOS)
    im.save(path,quality=88)
PH=['white_stucco','red_brick','medieval_red_brick','roof_slates_03','roof_slates_02','grey_roof_tiles_02','stone_brick_wall_001','plaster_stone_wall_02','hinoki_planks','brown_planks_03','concrete_pavement_02','pavement_03','asphalt_02','clean_asphalt','asphalt_04','cobblestone_floor_08','box_profile_metal_sheet','painted_worn_brick','white_sandstone_bricks','leafy_grass','forrest_ground_01','sparse_grass','winter_leaves','rocky_terrain_02','gravel_ground_01','japanese_sycamore','pine_bark','tree_bark_03']
AC=['WoodSiding009','RoofingTiles014A','RoofingTiles013A','RoofingTiles012A','PavingStones126A','PavingStones128','PavingStones070','Grass005','Grass008','Grass004','Ground037','Bark012','Bark007']
LEAF=['LeafSet016','LeafSet024','LeafSet014','LeafSet022','LeafSet019','LeafSet023','LeafSet029','Foliage001','Foliage006','Foliage002','Foliage003','Foliage004','PineNeedles001']
MODELS=['grass_medium_01','dandelion_01','celandine_01','shrub_01','shrub_03','shrub_04','fern_02','boulder_01','rock_moss_set_01','namaqualand_boulder_05','flower_gazania','periwinkle_plant','wooden_picnic_table']
def ph(a):
    if os.path.exists(f'tex/{a}/albedo.jpg'): return
    f=json.loads(get(f'https://api.polyhaven.com/files/{a}'))
    for n,ks in dict(albedo=['Diffuse','diff'],normal=['nor_gl'],ao=['AO'],rough=['Rough']).items():
        e=next((f[k] for k in ks if k in f),None)
        if e: save(get(e['1k']['jpg']['url']),f'tex/{a}/{n}.jpg','RGB' if n in('albedo','normal') else 'L')
def ac(a,leaf=False):
    if os.path.exists(f'tex/{a}'): return
    z=zipfile.ZipFile(io.BytesIO(get(f'https://ambientcg.com/get?file={a}_{"2K" if leaf else "1K"}-{"PNG" if leaf else "JPG"}.zip',90)))
    for n in z.namelist():
        for k,o,m in (('_Color.','albedo','RGB'),('_NormalGL.','normal','RGB'),('_AmbientOcclusion.','ao','L'),('_Roughness.','rough','L'),('_Opacity.','alpha','L')):
            if k in n: save(z.read(n),f'tex/{a}/{o}.jpg',m,1536 if leaf else 1024)
def model(a):
    if os.path.exists(f'models/{a}'): return
    f=json.loads(get(f'https://api.polyhaven.com/files/{a}'))['gltf']['1k']['gltf']
    tot=f['size']+sum(v['size'] for v in f['include'].values())
    print(a,tot//1024,'KB',flush=True)
    if tot>40e6: return
    os.makedirs(f'models/{a}',exist_ok=True)
    open(f'models/{a}/{a}.gltf','wb').write(get(f['url']))
    for p,v in f['include'].items():
        q=f'models/{a}/{p}'; os.makedirs(os.path.dirname(q),exist_ok=True); open(q,'wb').write(get(v['url']))
def run(fn,a,*k):
    try: fn(a,*k); print('ok',a,round(time.time()-T0),flush=True)
    except Exception as e: print('FAIL',a,repr(e)[:150],flush=True)
with cf.ThreadPoolExecutor(12) as ex:
    for a in PH: ex.submit(run,ph,a)
    for a in AC: ex.submit(run,ac,a)
    for a in LEAF: ex.submit(run,ac,a,True)
    for a in MODELS: ex.submit(run,model,a)
