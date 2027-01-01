"""Reads one ready-made person: the fine mesh, its skin weights and its bones, as plain arrays (cached)."""
import glob,numpy as np,pickle,os,sys
from cast import SOURCE
R=SOURCE+'/'
def load(n):
    """hipoly mesh of one person as plain arrays"""
    f=f'/tmp/rbcache/{n}.pkl'
    if os.path.exists(f): return pickle.load(open(f,'rb'))
    os.makedirs('/tmp/rbcache',exist_ok=True)
    import bpy; bpy.ops.wm.read_factory_settings(use_empty=True)
    d=glob.glob(R+'Assets/Avatars/*/'+n)[0]
    bpy.ops.import_scene.fbx(filepath=f'{d}/Export/{n}.fbx')
    a=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
    m=[o for o in bpy.data.objects if o.type=='MESH' and 'hipoly' in o.name][0]
    me=m.data;me.calc_loop_triangles();mw=np.array(m.matrix_world)
    V=np.array([v.co for v in me.vertices]);V=V@mw[:3,:3].T+mw[:3,3]
    T=np.array([t.vertices for t in me.loop_triangles]);TL=np.array([t.loops for t in me.loop_triangles])
    uv=np.zeros(len(me.loops)*2,np.float32);me.uv_layers[0].data.foreach_get('uv',uv);uv=uv.reshape(-1,2)
    nr=np.zeros(len(me.loops)*3,np.float32);me.corner_normals.foreach_get('vector',nr);nr=nr.reshape(-1,3)@np.linalg.inv(mw[:3,:3]);nr/=np.linalg.norm(nr,axis=1,keepdims=True)
    mats=[x.name.split('_')[-1] for x in me.materials];tm=np.array([t.material_index for t in me.loop_triangles])
    g=[x.name for x in m.vertex_groups]
    W=[[(g[e.group],e.weight) for e in v.groups if e.weight>0] for v in me.vertices]
    bones=[(b.name,b.parent.name if b.parent else None,np.array(a.matrix_world@b.matrix_local)) for b in a.data.bones]
    r=dict(name=n,V=V,T=T,UV=uv[TL],N=nr[TL],mats=mats,tm=tm,W=W,bones=bones,dir=d)
    pickle.dump(r,open(f,'wb'));return r
