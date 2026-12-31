"""Draws a car on this computer with the game's own Car.shader (as it stands, or as it was at a commit), without Unity, and shows what a change does to its look:
    python3 tools/cars/before_after.py [commit]        five cars at four times of day; writes look.png: now, and beside it six times the difference to the commit (HEAD)
Needs moderngl and PyOpenGL (pip), glslangValidator and spirv-cross (apt). The sun's shadow map is left out: everything stands in the sun."""
import json, math, os, struct, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE + '/../mali', HERE + '/ready']
import cycles as C, moderngl, numpy as np
from PIL import Image
import show as S
CARS=C.ROOT+'/Assets/_Friendvale/Art/Cars/Resources/Cars/'
lin=lambda c: np.where(np.asarray(c,float)<=.04045,np.asarray(c,float)/12.92,((np.asarray(c,float)+.055)/1.055)**2.4)
def read(name):
    d=open(CARS+name+'.bytes','rb').read(); nn,lv=struct.unpack('<ii',d[4:12]); n=np.frombuffer(d,'<f4',nn,12); at=12+nn*4
    pts,sol,gl=struct.unpack('<iii',d[at:at+12]); at+=16
    V=np.frombuffer(d,np.uint8,pts*36,at); at+=pts*36; T=np.frombuffer(d,'<u2',sol+gl,at)
    return n,V.tobytes(),T[:sol].astype('<u4'),T[sol:].astype('<u4')
def look(eye,to): 
    f=to-eye; f/=np.linalg.norm(f); r=np.cross([0,1,0],f); r/=np.linalg.norm(r); u=np.cross(f,r); m=np.eye(4); m[0,:3]=r; m[1,:3]=u; m[2,:3]=f; m[:3,3]=-m[:3,:3]@eye; return m
def persp(fov,a,n=.1,f=100): t=1/math.tan(math.radians(fov)/2); return np.array([[t/a,0,0,0],[0,t,0,0],[0,0,(f+n)/(f-n),-2*f*n/(f-n)],[0,0,1,0]])
def main(car,at,out,mood='Noon',finish=(.36,0,0),film=(0,0,0,0),paint=(150,26,22),eye=(3.4,1.5,4.6),fov=36,lamps=(.4,.35,0,0),W=1100,H=620):
    ctx=moderngl.create_context(standalone=True,backend='egl'); ctx.enable(moderngl.DEPTH_TEST|moderngl.CULL_FACE)
    n,V,sol,gla=read(car); mo=S.MOODS[mood]; ele,azi=S.SUNS[mood]
    sun=np.array([math.cos(math.radians(ele))*math.sin(math.radians(azi)),math.sin(math.radians(ele)),math.cos(math.radians(ele))*math.cos(math.radians(azi))])
    old=at is not None and '_Street' in C.read('Assets/_Friendvale/Art/Cars/Resources/Cars/Car.shader',at)       # before the cube of mirror.py
    ss=2; fb=ctx.framebuffer([ctx.texture((W*ss,H*ss),4)],ctx.depth_renderbuffer((W*ss,H*ss))); fb.use(); fb.clear(.35,.42,.5,1)
    q=np.frombuffer(V,np.dtype([('p','<f4',3),('n','<i2',4),('t','<i2',4),('c','u1',4),('u','<u2',2)]))
    vb=ctx.buffer(np.concatenate([q['p'],q['n']/32767.,q['t']/32767.,q['c']/255.,q['u']/65535.],1).astype('f4').tobytes())
    ey=np.array(eye,float); VP=persp(fov,W/H)@look(ey,np.array([0,.62,0]))
    def tex(p,srgb): 
        im=Image.open(CARS+p).convert('RGBA'); a=np.asarray(im).astype(np.float32)/255
        if srgb: a=np.concatenate([lin(a[...,:3]),a[...,3:]],2).astype(np.float32)
        t=ctx.texture(im.size,4,a[::-1].astype('f2').tobytes(),dtype='f2'); t.build_mipmaps(); t.anisotropy=4; return t
    T={'_Sheet':tex(car+'_color.png' if os.path.exists(CARS+car+'_color.png') else car+'_color.jpg',True),'_Surface':tex(car+'_surface.png',False),'_Dust':tex('dust.png',False)}
    if old: 
        im=Image.open(HERE+'/ready/street.png').convert('RGBA'); a=np.asarray(im).astype(np.float32)/255; a=np.concatenate([lin(a[...,:3]),a[...,3:]],2)
        t=ctx.texture(im.size,4,a[::-1].astype('f2').tobytes(),dtype='f2'); t.build_mipmaps(); t.repeat_y=False; T['_Street']=t
    else:
        d=np.frombuffer(open(CARS+'mirror.bytes','rb').read(),np.uint8); s=128
        import OpenGL.GL as GL
        t=ctx.texture_cube((s,s),4,None,dtype='f2'); T['_Mirror']=t; GL.glBindTexture(GL.GL_TEXTURE_CUBE_MAP,t.glo); o=0;k=s;m=0
        while k:
            for f in range(6):
                a=d[o:o+k*k*4].reshape(k,k,4).astype(np.float32)/255; o+=k*k*4; a=np.concatenate([lin(a[...,:3]),a[...,3:]],2).astype(np.float32)
                GL.glTexImage2D(GL.GL_TEXTURE_CUBE_MAP_POSITIVE_X+f,m,GL.GL_RGBA16F,k,k,0,GL.GL_RGBA,GL.GL_FLOAT,a.tobytes())
            k//=2;m+=1
        GL.glTexParameteri(GL.GL_TEXTURE_CUBE_MAP,GL.GL_TEXTURE_MIN_FILTER,GL.GL_LINEAR_MIPMAP_LINEAR); GL.glTexParameteri(GL.GL_TEXTURE_CUBE_MAP,GL.GL_TEXTURE_MAX_LEVEL,m-1); GL.glTexParameteri(GL.GL_TEXTURE_CUBE_MAP,GL.GL_TEXTURE_MAG_FILTER,GL.GL_LINEAR)
    sky,side,gro=[lin(q) for q in mo[3:6]]
    v4=lambda a,b=1.: tuple(float(x) for x in a)+(b,)
    U=dict(_M=np.eye(4),_VP=VP,_S=np.eye(4),_WorldSpaceCameraPos=tuple(ey),_MainLightPosition=v4(sun,0),_MainLightColor=v4(lin(mo[0])*mo[1]),_MainLightShadowParams=(1,0,0,1),
      _FvSky=v4(sky),_FvHorizon=v4(side),_FvGround=v4(gro),_FvUp=v4(sky-side,0),_FvDown=v4(gro-side,0),_FvFogColor=(.6,.7,.8,1),_FvFog=(200,1/500,0.,0),_FvGrade=v4(mo[8],mo[2]),_FvNight=(mo[6],mo[7],0,0),
      _Paint=v4(lin(np.array(paint)/255)),_Finish=(finish[0],finish[1],finish[1]/(.88-.16*finish[1]),0),_Film=film,_Axles=tuple(n[:4]),_Turn=(0,0,0,0),_Drop=(0,)*4,_Column=tuple(n[5:9]),_Doors=(0,0,float(n[15]),float(n[16])),_Flat=(0,)*4,_Lamps=lamps,_Under=.8,_Burnt=0.,_Src=1.,_Dst=0.,_Cull=2.)
    for idx,glass in ((sol,False),(gla,True)):
        d=['_FLAKES']*(finish[1]>0)+['_GLASS']*glass
        if old: d=[]
        C.translate(C.source('Assets/_Friendvale/Art/Cars/Resources/Cars/Car.shader',at,{}),TMP+'/o',d)
        vs,fs=[open(TMP+'/o.%s.glsl'%q).read() for q in('vert','frag')]
        fs=fs.replace('precision mediump float;','precision highp float;'); 
        pr=ctx.program(vertex_shader=vs,fragment_shader=fs)
        import OpenGL.GL as GL
        cnt=GL.glGetProgramiv(pr.glo,GL.GL_ACTIVE_UNIFORMS); GL.glUseProgram(pr.glo); unit=0
        for i in range(cnt):
            nm,size,ty=GL.glGetActiveUniform(pr.glo,i); nm=nm.decode() if isinstance(nm,bytes) else str(nm); loc=GL.glGetUniformLocation(pr.glo,nm); base=nm.split('.')[-1].split('[')[0]
            smp=[k for k in T if k in nm]
            if ty in(GL.GL_SAMPLER_2D,GL.GL_SAMPLER_CUBE,GL.GL_SAMPLER_2D_SHADOW):
                if smp: T[smp[0]].use(unit); GL.glUniform1i(loc,unit); unit+=1
                else: GL.glUniform1i(loc,15); print('no texture for',nm)
                continue
            if base not in U: continue
            val=U[base]
            if ty==GL.GL_FLOAT_MAT4: GL.glUniformMatrix4fv(loc,1,GL.GL_FALSE,np.asarray(val,'f4').reshape(16) if ROW else np.asarray(val,'f4').T.reshape(16))
            elif ty==GL.GL_FLOAT_VEC4: GL.glUniform4f(loc,*(tuple(val)+(0,))[:4])
            elif ty==GL.GL_FLOAT_VEC3: GL.glUniform3f(loc,*val[:3])
            elif ty==GL.GL_FLOAT_VEC2: GL.glUniform2f(loc,*val[:2])
            elif ty==GL.GL_FLOAT: GL.glUniform1f(loc,float(val) if np.isscalar(val) else float(val[0]))
        va=ctx.vertex_array(pr,[(vb,'3f 4f 4f 4f 2f','v_positionOS','v_normalOS','v_tangentOS','v_marks','v_uv')],ctx.buffer(idx.tobytes()),skip_errors=True)
        if glass: ctx.enable(moderngl.BLEND); ctx.blend_func=moderngl.SRC_ALPHA,moderngl.ONE_MINUS_SRC_ALPHA; fb.depth_mask=False
        ctx.front_face='cw'; va.render()
        fb.depth_mask=True; ctx.disable(moderngl.BLEND)
    im=np.frombuffer(fb.color_attachments[0].read(),np.uint8).reshape(H*ss,W*ss,4)[::-1,:,:3].astype(float)/255
    im=im.reshape(H,ss,W,ss,3).mean((1,3)); im=np.where(im<=.0031308,im*12.92,1.055*np.maximum(im,1e-6)**(1/2.4)-.055)
    Image.fromarray((np.clip(im,0,1)*255+.5).astype(np.uint8)).save(out); return im
ROW = True

CASES = [('grand_tourer', dict()), ('sport_sedan', dict(finish=(.62, .35, 0), paint=(30, 60, 110), eye=(-3.6, 1.4, 3.9), mood='Morning')),
         ('luxury_suv', dict(film=(.8, .6, 0, 0), paint=(200, 200, 195), eye=(3.8, 1.6, -4.4), mood='Evening')), ('executive_sedan', dict(film=(0, 0, .9, .9), paint=(20, 20, 24), eye=(-3.2, 1.2, -4.2), mood='Night')),
         ('executive_sedan', dict(paint=(30, 45, 90), eye=(5.4, 1.6, .47), mood='Morning'))]      # the last looks into the sun: there a gleam's shape shows

if __name__ == '__main__':
    import tempfile
    TMP = tempfile.mkdtemp(); at = sys.argv[1] if len(sys.argv) > 1 else 'HEAD'; rows = []
    for car, k in CASES:
        b, a = main(car, None, TMP + '/b.png', **k), main(car, at, TMP + '/a.png', **k); d = np.abs(a - b)
        print(f'{car:18} mean difference {d.mean() * 255:.2f} of 255, clearly different dots {(d.max(2) > .06).mean() * 100:.2f} %')
        rows.append(np.concatenate([b[90:600, 150:950], d[90:600, 150:950] * 6], 1))
    Image.fromarray((np.clip(np.concatenate(rows), 0, 1) * 255).astype(np.uint8)).save('look.png')
