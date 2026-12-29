from mock import *
import os
C=Cast.one
def frame(E0,L):
    E0=np.array(E0,float);T=np.array(L,float)-E0;f=np.array([T[0],0,T[2]]);f/=np.linalg.norm(f);r=np.array([f[2],0,-f[0]])
    return T,(lambda d,s:((f*d+r*s)[0],(f*d+r*s)[2])),math.degrees(math.atan2(-f[0],-f[2]))
eye=np.array([0,1.7,0.])
T,at,turn=frame((1000,1.7,1080),(930,2.2,1092))
P=[C.person('m',("m01","denim_jacket","light_jeans"),'idle',2.0,at(5.0,2.65),turn+8),
   C.person('f',("f03","long_kurta","olive_trousers"),'idle',3.4,at(4.7,3.7),turn+18),
   C.person('f',("f02","pink_shirt","sky_jeans"),'idle',4.3,at(6.0,4.3),turn+22)]
compose('town-street-morning.png',P,eye,eye+T,'morning','s_join.png',top=150)
T,at,turn=frame((1024,1.7,982),(1024,4,1040))
P=[C.person('m',("m03","track_jacket","khaki_shorts"),'idle',3.0,at(3.6,1.9),turn+22)]
compose('town-square-morning.png',P,eye,eye+T,'morning','s_clothes.png',top=480,zoom=1.15,left=200)
