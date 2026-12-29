from mock import *
C=Cast.one
def frame(E0,L):
    E0=np.array(E0,float);T=np.array(L,float)-E0;f=np.array([T[0],0,T[2]]);f/=np.linalg.norm(f);r=np.array([f[2],0,-f[0]])
    return T,(lambda d,s:((f*d+r*s)[0],(f*d+r*s)[2])),math.degrees(math.atan2(-f[0],-f[2]))
Y=1.7
T,at,turn=frame((1000,1.7,1080),(930,2.2,1092))
eye=np.array([0,Y,0.])
P=[C.person('m',("m03","red_henley","indigo_jeans"),'stroll',3.0,at(3.15,.55),turn-4),
   C.person('f',("f03","long_kurta","olive_trousers"),'stroll',3.4,at(3.5,1.45),turn+4),
   C.person('m',("m01","denim_jacket","light_jeans"),'stroll',2.2,at(5.0,.15),turn+3),
   C.person('f',("f02","pink_shirt","sky_jeans"),'stroll',4.3,at(4.7,2.5),turn+10)]
compose('town-street-morning.png',P,eye,eye+T,'morning','s_menu.png',top=150)
T,at,turn=frame((1024,1.7,982),(1024,4,1040))
P=[C.person('m',("m03","red_henley","indigo_jeans"),'stroll',3.0,at(5.0,0),turn+180),
   C.person('f',("f03","long_kurta","olive_trousers"),'stroll',3.4,at(8.2,1.7),turn+172),
   C.person('m',("m01","denim_jacket","light_jeans"),'stroll',2.2,at(9.5,-1.6),turn+184),
   C.person('f',("f02","pink_shirt","sky_jeans"),'idle',4.3,at(12.5,1.25),turn-6)]
compose('town-square-noon.png',P,eye,eye+T,'noon','s_play.png',top=230)
