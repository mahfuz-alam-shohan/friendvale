"""Rocketbox motion file -> world matrix of every bone at every frame, cached as npz"""
import bpy,sys,os,numpy as np,glob
from cast import SOURCE
os.makedirs('/tmp/anim',exist_ok=True)
for f in sys.argv[1:]:
    n=os.path.basename(f).replace('.max.fbx','').replace(' ','_');o='/tmp/anim/'+n+'.npz'
    if os.path.exists(o): continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SOURCE+'/'+f)
    A=[x for x in bpy.data.objects if x.type=='ARMATURE'][0];s=bpy.context.scene
    a,b=[int(round(v)) for v in A.animation_data.action.frame_range]
    B=[x for x in A.pose.bones if not x.name.endswith('Nub')]
    G=np.zeros((b-a+1,len(B),4,4),np.float64)
    for i,fr in enumerate(range(a,b+1)):
        s.frame_set(fr);w=np.array(A.matrix_world)
        for j,p in enumerate(B): G[i,j]=w@np.array(p.matrix)
    np.savez_compressed(o,G=G.astype(np.float32),names=[x.name for x in B],parent=[x.parent.name if x.parent else '' for x in B],rest=np.array([np.array(A.matrix_world@x.bone.matrix_local) for x in B]),fps=s.render.fps)
