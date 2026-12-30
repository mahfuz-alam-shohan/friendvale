"""Looks for mistakes in our shaders without Unity, in every variant. python3 tools/check/shaders.py [files under Art...]   needs glslangValidator (apt: glslang-tools)"""
import re,subprocess,sys,os,itertools,tempfile,glob
HERE=os.path.dirname(os.path.abspath(__file__)); A=HERE+'/../../Assets/_Friendvale/Art/'; core=open(HERE+'/core.hlsl.txt').read(); TMP=tempfile.mkdtemp()
def inc(t,seen):
    def r(m):
        p=m[1]
        if p in seen: return ''
        seen.add(p)
        if p.startswith('Packages'): 
            if 'core' in seen: return ''
            seen.add('core'); return core
        return inc(open(A+'Shaders/'+os.path.basename(p)).read(),seen)
    return re.sub(r'#include "([^"]+)"',r,t)
def one(job):
    f,i,pre,body,kw=job
    v=re.search(r'#pragma vertex (\w+)',body)[1]; fr=re.search(r'#pragma fragment (\w+)',body)[1]; out=[]
    t=inc(pre+body,set())
    for st,e in (('vert',v),('frag',fr)):
        p=f'{TMP}/{abs(hash((f,i,kw,st)))}.hlsl'; open(p,'w').write(''.join(f'#define {k} 1\n' for k in kw)+t)
        r=subprocess.run(['glslangValidator','-D','-V','--auto-map-bindings','--auto-map-locations','-S',st,'-e',e,'-o',p+'.spv',p],capture_output=True,text=True)
        err=[l for l in (r.stdout+r.stderr).splitlines() if 'ERROR' in l]; 
        if err:
            n=re.search(r':(\d+):',err[0]); L=open(p).read().splitlines(); out.append((os.path.basename(f),i,st,kw,err[0].replace(p,''),L[int(n[1])-1].strip()[:160] if n else ''))
        os.remove(p)
    return out
jobs=[]
for f in sys.argv[1:] or sorted(os.path.relpath(p,A) for p in glob.glob(A+'**/*.shader',recursive=True)):
    s=open(A+f).read(); pre='\n'.join(re.findall(r'HLSLINCLUDE(.*?)ENDHLSL',s,re.S))
    for i,b in enumerate(re.findall(r'HLSLPROGRAM(.*?)ENDHLSL',s,re.S)):
        if 'UnityCG' in b: continue
        ks=[[k for k in m.split() if k!='_']+[None] for m in re.findall(r'#pragma (?:multi_compile\w*|shader_feature\w*) (.*)',b)]
        for c in itertools.product(*ks): jobs.append((f,i,pre,b,tuple(k for k in c if k)))
from concurrent.futures import ThreadPoolExecutor
n=0
with ThreadPoolExecutor(8) as x:
    for o in x.map(one,jobs):
        for q in o: n+=1; (n<12) and print(*q)
print(len(jobs),'variants,',n,'errors')
