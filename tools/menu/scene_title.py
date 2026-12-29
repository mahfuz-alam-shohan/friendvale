from scenes import *
T,at,turn=frame((1024,1.7,982),(1024,4,1040))
P=[C.person('m',("m03","red_henley","indigo_jeans"),'stroll',3.0,at(7.3,-.62),turn+181),
   C.person('f',("f03","long_kurta","olive_trousers"),'stroll',3.4,at(7.4,.55),turn+178),
   C.person('m',("m01","denim_jacket","light_jeans"),'stroll',2.2,at(7.7,-1.8),turn+182),
   C.person('f',("f02","pink_shirt","sky_jeans"),'stroll',4.3,at(7.8,1.65),turn+179)]
compose('town-square-evening.png',P,eye,eye+T,'evening','s_title.png',top=70)
