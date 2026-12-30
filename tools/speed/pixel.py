import re,subprocess,sys,os,hashlib
HERE=os.path.dirname(os.path.abspath(__file__)); LIB=os.environ.get('CHIP',HERE); REPO=os.environ.get('REPO',HERE+'/../..'); A='Assets/_Friendvale/Art/'
CORE='''
#define half min16float
#define half2 min16float2
#define half3 min16float3
#define half4 min16float4
#define half3x3 min16float3x3
#define TEXTURE2D(x) Texture2D x
#define TEXTURE2D_ARRAY(x) Texture2DArray x
#define TEXTURECUBE(x) TextureCube x
#define TEXTURE2D_SHADOW(x) Texture2D x
#define SAMPLER(x) SamplerState x
#define SAMPLER_CMP(x) SamplerComparisonState x
#define SAMPLE_TEXTURE2D(t,s,u) (half4)t.Sample(s,u)
#define SAMPLE_TEXTURE2D_LOD(t,s,u,l) (half4)t.SampleLevel(s,u,l)
#define SAMPLE_TEXTURE2D_BIAS(t,s,u,l) (half4)t.SampleBias(s,u,l)
#define SAMPLE_TEXTURE2D_ARRAY(t,s,u,i) ((half4)t.Sample(s,float3(u,i)))
#define SAMPLE_TEXTURE2D_ARRAY_BIAS(t,s,u,i,b) ((half4)t.SampleBias(s,float3(u,i),b))
#define SAMPLE_TEXTURE2D_ARRAY_LOD(t,s,u,i,l) ((half4)t.SampleLevel(s,float3(u,i),l))
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t,s,u,i,x,y) ((half4)t.SampleGrad(s,float3(u,i),x,y))
#define SAMPLE_TEXTURE2D_SHADOW(t,s,c) (half)t.SampleCmpLevelZero(s,(c).xy,(c).z)
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define UNITY_BRANCH [branch]
#define UNITY_REVERSED_Z 1
#define UNITY_NEAR_CLIP_VALUE 1.0
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_TRANSFER_INSTANCE_ID(a,b)
float4 _Time; float3 _WorldSpaceCameraPos; float4x4 U_M,U_VP; float4 _ScreenParams,_ProjectionParams;
float4 _MainLightPosition; half4 _MainLightColor; float4x4 _MainLightWorldToShadow; float4 _MainLightShadowParams,_MainLightShadowmapSize;
Texture2D _MainLightShadowmapTexture; SamplerComparisonState sampler_LinearClampCompare;
float3 TransformObjectToWorld(float3 p){return mul(U_M,float4(p,1)).xyz;} float4 TransformWorldToHClip(float3 p){return mul(U_VP,float4(p,1));} float4 TransformObjectToHClip(float3 p){return TransformWorldToHClip(TransformObjectToWorld(p));}
float3 TransformObjectToWorldNormal(float3 n){return normalize(mul((float3x3)U_M,n));} float3 TransformObjectToWorldDir(float3 n){return normalize(mul((float3x3)U_M,n));} float3 TransformObjectToWorldDir(float3 n,bool b){return mul((float3x3)U_M,n);} float GetOddNegativeScale(){return 1;}
float4 TransformWorldToShadowCoord(float3 p){return float4(mul(_MainLightWorldToShadow,float4(p,1)).xyz,0);} float3 ApplyShadowBias(float3 a,float3 b,float3 c){return a;}
struct Light{half3 direction;half3 color;half distanceAttenuation;half shadowAttenuation;}; Light GetMainLight(){Light l;l.direction=(half3)_MainLightPosition.xyz;l.color=_MainLightColor.rgb;l.distanceAttenuation=1.0h;l.shadowAttenuation=1.0h;return l;}
struct SSD{float4 shadowmapSize;}; SSD GetMainLightShadowSamplingData(){SSD s;s.shadowmapSize=_MainLightShadowmapSize;return s;} half4 GetMainLightShadowParams(){return (half4)_MainLightShadowParams;}
half Tap(float2 u,float z){return (half)_MainLightShadowmapTexture.SampleCmpLevelZero(sampler_LinearClampCompare,u,z);}
#ifdef _SHADOWS_SOFT
void Tri(float o,out float4 a,out float4 b){float t=o+0.5,q=t*t*0.5,m=min(o,0),x=max(o,0);a.x=q-o;b.w=q;a.w=1-o;float h=1-m*m;b.y=h+0;b.x=a.x;b.z=1+o-x*x;a.y=b.x;a.z=b.y;b.x=a.x*0.16;}
half MainLightRealtimeShadow(float4 c){ // Unity's 5x5 tent, nine reads
 float4 z=_MainLightShadowmapSize; float2 t=c.xy*z.zw,k=floor(t+0.5),o=t-k; float4 xa,xb,ya,yb; Tri(o.x,xa,xb);Tri(o.y,ya,yb);
 float3 gx=float3(xa.x+xa.y,xa.z+xa.w,xb.x+xb.y)*0.16,gy=float3(ya.x+ya.y,ya.z+ya.w,yb.x+yb.y)*0.16,fx=float3(xa.y,xa.w,xb.y)/gx-float3(2.5,0.5,-1.5),fy=float3(ya.y,ya.w,yb.y)/gy-float3(2.5,0.5,-1.5);
 fx*=z.xxx;fy*=z.yyy;float2 b=k*z.xy;half s=0;
 [unroll]for(int j=0;j<3;j++)[unroll]for(int i=0;i<3;i++)s+=(half)(gx[i]*gy[j])*Tap(b+float2(fx[i],fy[j]),c.z);
 half p=(half)_MainLightShadowParams.x; return (c.z<=0||c.z>=1)?1.0h:1.0h-p+s*p;}
#else
half MainLightRealtimeShadow(float4 c){half s=Tap(c.xy,c.z);half p=(half)_MainLightShadowParams.x;return (c.z<=0||c.z>=1)?1.0h:1.0h-p+s*p;}
#endif
half GetMainLightShadowFade(float3 p){float3 d=p-_WorldSpaceCameraPos;return (half)saturate(dot(d,d)*_MainLightShadowParams.z+_MainLightShadowParams.w);}
'''
def text(rev,p):
    return open(f'{REPO}/{p}').read() if rev=='.' else subprocess.run(['git','-C',REPO,'show',f'{rev}:{p}'],capture_output=True,text=True).stdout
def inc(t,rev,seen):
    def r(m):
        p=m[1]
        if p in seen: return ''
        seen.add(p)
        if p.startswith('Packages'):
            if 'core' in seen: return ''
            seen.add('core'); return CORE
        return inc(text(rev,A+'Shaders/'+os.path.basename(p)),rev,seen)
    return re.sub(r'#include "([^"]+)"',r,t)
def push(t):
    # Constants sit in the chip's uniform registers, as the phone's own driver does it: one block of push constants.
    t=re.sub(r'(?m)^\s*CBUFFER_(START\(\w+\)|END)\s*$','',t); depth=0; keep=[]; small=[]; big=[]
    for l in t.split('\n'):
        m=re.match(r'\s*(?:(?:half|float)[234]?(?:x4)? +[_U]\w*(?: *, *\w+)*;\s*)+(//.*)?$',l) if depth==0 else None
        if m:
            for ty,names in re.findall(r'((?:half|float)[234]?(?:x4)?) +([_U]\w*(?: *, *\w+)*);',l): (big if 'x4' in ty or re.search('_Time|_ScreenP|_Proj|_Fv(Wind|Fog$)',names) else small).append(f'{ty} {names};')
        else: keep.append(l)
        if not l.startswith('#'): depth+=l.count('{')-l.count('}')
    k=[i for i,l in enumerate(keep) if l.startswith('#define half3x3')][0]+1
    keep[k:k]=['[[vk::push_constant]] cbuffer PushC {',*small,'};','cbuffer BigC {',*big,'};']
    return '\n'.join(keep)
T='/tmp/pixel/'; os.makedirs(T,exist_ok=True)
open(T+'icd.json','w').write('{"ICD":{"api_version":"1.4.318","library_path":"'+LIB+'/libvulkan_panfrost.so"},"file_format_version":"1.0.1"}')
import shutil; shutil.copy(LIB+'/stat',T+'stat'); os.chmod(T+'stat',0o755)
def bench(rev,f,kw=(),n=0,sub=None):
    s=text(rev,A+f)
    if sub: s=sub(s)
    pre='\n'.join(re.findall(r'HLSLINCLUDE(.*?)ENDHLSL',s,re.S)); body=re.findall(r'HLSLPROGRAM(.*?)ENDHLSL',s,re.S)[n]
    t=''.join(f'#define {k} 1\n' for k in kw)+push(inc(pre+body,rev,set())); h=hashlib.md5(t.encode()).hexdigest()[:10]; b={}
    na=0
    for st,e in (('vert',re.search(r'#pragma vertex (\w+)',body)[1]),('frag',re.search(r'#pragma fragment (\w+)',body)[1])):
        p=T+h+st; open(p,'w').write(t)
        r=subprocess.run(['glslangValidator','-D','-V','--auto-map-bindings','--auto-map-locations','--shift-UBO-binding','0','-S',st,'-e',e,'--source-entrypoint',e,'-o',p+'.spv',p],capture_output=True,text=True)
        if 'ERROR' in r.stdout: print(r.stdout[:1500]); raise SystemExit
        d=subprocess.run(['spirv-dis','--raw-id',p+'.spv'],capture_output=True,text=True).stdout
        bi=dict(re.findall(r'OpDecorate (%\d+) Binding (\d+)',d))
        for v,ty,c in re.findall(r'(%\d+) = OpVariable (%\d+) (\w+)',d):
            if v in bi:
                pt=re.search(re.escape(ty)+r' = OpTypePointer \w+ (%\d+)',d)[1]; o=re.search(re.escape(pt)+r' = (\w+)',d)[1]
                b[(st,int(bi[v]))]={'OpTypeSampler':0,'OpTypeImage':2,'OpTypeStruct':6}[o]
            elif c=='Input' and st=='vert' and re.search(r'OpDecorate '+re.escape(v)+' Location',d): na+=1
    # both stages number their own bindings: move the vertex ones up by 32
    p=T+h+'vert.spv'; d=subprocess.run(['spirv-dis','--raw-id',p],capture_output=True,text=True).stdout
    d=re.sub(r'(OpDecorate %\d+ Binding )(\d+)',lambda m:m[1]+str(int(m[2])+32),d); open(p+'asm','w').write(d); subprocess.run(['spirv-as','--preserve-numeric-ids','--target-env','vulkan1.1',p+'asm','-o',p],check=True)
    L=' '.join(f'{k[1]+(32 if k[0]=="vert" else 0)}:{ty}' for k,ty in b.items())
    # entry point keeps its name
    for x in ('vert','frag'):
        d=subprocess.run(['spirv-dis','--raw-id',T+h+x+'.spv'],capture_output=True,text=True).stdout
        d=re.sub(r'(OpEntryPoint \w+ %\d+ )"\w+"',r'\1"main"',d); open(T+'e.asm','w').write(d); subprocess.run(['spirv-as','--preserve-numeric-ids','--target-env','vulkan1.1',T+'e.asm','-o',T+h+x+'.spv'],check=True)
    env=dict(os.environ,LD_PRELOAD=LIB+'/libpanfrost_noop_drm_shim.so',VK_ICD_FILENAMES=T+'icd.json',PAN_I_WANT_A_BROKEN_VULKAN_DRIVER='1',MESA_SHADER_CACHE_DISABLE='1')
    r=subprocess.run([T+'stat',T+h+'vert.spv',T+h+'frag.spv',str(na),L],capture_output=True,text=True,env=env)
    out={}
    for l in r.stdout.splitlines():
        q=l.split('|'); out[q[0]]={k:float(v) for k,v in (x.split('=') for x in q[1:])}
    if not out: print('RUN',r.stdout[-400:],r.stderr[-1200:])
    return out
def row(name,o):
    f=o.get('fragment',{}); print(name.ljust(40),'pixel: sums %.1f, pictures %.1f, inputs %.1f, threads %d'%(f['Arithmetic'],f['Texture'],f['Varying'],f['Threads']),'| corner: sums %.1f'%(o['vertex']['Arithmetic']+o.get('varying',{}).get('Arithmetic',0)))
if __name__=='__main__':
    # python3 tools/speed/pixel.py REVISION... ("." is the working copy)
    for f in ('Shaders/Building.shader','Shaders/Land.shader','Shaders/Foliage.shader','Shaders/Grass.shader','Cars/Resources/Cars/Car.shader'):
        for kw,q in ((('_MAIN_LIGHT_SHADOWS',),'Low, Medium'),(('_MAIN_LIGHT_SHADOWS','_SHADOWS_SOFT'),'High')):
            for r in sys.argv[1:] or ['a0aab4e','b575ddd','.']: row(f"{f.split('/')[-1]} {q} {r}",bench(r,f,kw))
