// the other screens in the chosen look, "Open air": a white sheet cut along the slope of the logo's V, the town beside it
const {createCanvas,loadImage,W,H,text,width,rr,fs}=require('./lib');const {logo,dots,disc,INK,SUN,K}=require('./a');const icon=require('./icons'),map=require('./map'),phone=require('./phone');
const PAPER='#FBFCFA',MIST='#E8EEE9',GREY='#5d6f67',GREEN='#1B6B4A',F='Anek100-';const X=176,TOP=1740;const edge=y=>TOP-y*K;
function sheet(c,title){c.fillStyle=PAPER;c.beginPath();c.moveTo(0,0);c.lineTo(edge(0),0);c.lineTo(edge(H),H);c.lineTo(0,H);c.closePath();c.fill();
 c.fillStyle=MIST;c.beginPath();c.arc(X+50,112,50,0,7);c.fill();icon(c,'back',X+48,112,60,INK);text(c,title,X+132,142,{font:F+'800',size:88,fill:INK,track:-.01})}
const bg=async(f)=>{const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/'+f),0,0);return [cv,c]};
const slab=(c,x,y,w,h,col)=>{c.fillStyle=col;c.beginPath();c.moveTo(x,y);c.lineTo(x+w+h*K,y);c.lineTo(x+w,y+h);c.lineTo(x,y+h);c.closePath();c.fill()};
async function join(){const [cv,c]=await bg('s_join.png');sheet(c,'Join a friend');
 text(c,"Type the code on your friend's screen",X,246,{font:F+'500',size:42,fill:GREY});
 const code='KR7M';for(let i=0;i<6;i++){const x=X+i*158,y=286;c.fillStyle=MIST;rr(c,x,y,138,164,14);c.fill();if(code[i])text(c,code[i],x+69,y+122,{font:F+'800',size:116,fill:INK,align:'center'});if(i===code.length){c.fillStyle=SUN;c.fillRect(x+28,y+126,82,12)}}
 icon(c,'erase',X+6*158+62,368,92,INK);
 const L='BCDFGHJKLMNPQRSTVWXZ23456789';for(let i=0;i<28;i++){const x=X+(i%7)*150+68,y=562+Math.floor(i/7)*128;text(c,L[i],x,y+26,{font:F+'600',size:74,fill:INK,align:'center'})}
 phone(cv,'/home/user/w/C-join.png')}
async function friends(){const [cv,c]=await bg('s_play.png');sheet(c,'Friends');
 text(c,'Your code',X,246,{font:F+'500',size:42,fill:GREY});text(c,'KR7 M4D',X-4,378,{font:F+'800',size:150,fill:INK,track:.03});
 slab(c,X+650,268,250,116,SUN);icon(c,'share',X+722,324,62,INK);text(c,'Send',X+772,344,{font:F+'700',size:58,fill:INK});
 let y=478;const col={Amina:'#1d7f5c'};for(const [n,where] of [['Amina','Town square'],['Daniel','Town square'],['Lucy','Town square'],['Omar','Main Street']]){c.fillStyle=MIST;c.fillRect(X,y-24,960,3);c.fillStyle='#1d7f5c';c.beginPath();c.arc(X+16,y+38,14,0,7);c.fill();text(c,n,X+56,y+56,{font:F+'600',size:58,fill:INK});text(c,where,X+330,y+54,{font:F+'400',size:44,fill:GREY});icon(c,'close',X+910,y+37,50,GREY);y+=112}
 c.fillStyle=MIST;c.fillRect(X,y-24,960,3);text(c,'New friends can join',X,y+58,{font:F+'600',size:50,fill:INK});toggle(c,X+830,y+6,true);
 phone(cv,'/home/user/w/C-friends.png')}
function toggle(c,x,y,on){c.fillStyle=on?GREEN:'#b9c5bf';rr(c,x,y,130,70,35);c.fill();c.fillStyle='#fff';c.beginPath();c.arc(on?x+95:x+35,y+35,27,0,7);c.fill()}
async function clothes(){const [cv,c]=await bg('s_clothes.png');sheet(c,'Clothes');
 let x=X;for(const [s,on] of [['Face',0],['Top',1],['Trousers',0]]){const w=width(c,s,{font:F+'700',size:58});text(c,s,x,264,{font:F+(on?'700':'500'),size:58,fill:on?INK:GREY});if(on){c.fillStyle=SUN;c.fillRect(x,284,w,12)}x+=w+76}
 const t=['track_jacket','red_henley','denim_jacket','striped_polo','cream_sweater','hoodie','blue_shirt','blazer'];const w=242,h=306;for(let i=0;i<8;i++){const x=X+(i%4)*(w+16),y=342+Math.floor(i/4)*(h+16);c.save();rr(c,x,y,w,h,16);c.fillStyle=i===0?SUN:MIST;c.fill();c.clip();const im=await loadImage(`/home/user/w/thumb/top_${t[i]}.png`);const s=(h-20)/im.height;c.drawImage(im,x+(w-im.width*s)/2,y+20,im.width*s,im.height*s);c.restore()}
 phone(cv,'/home/user/w/C-clothes.png')}
async function settings(){const [cv,c]=await bg('s_join.png');sheet(c,'Settings');
 const row=(y,l)=>{text(c,l,X,y+20,{font:F+'600',size:54,fill:INK})};const pick=(y,opts,on)=>{let x=X+420;opts.forEach((o,i)=>{const w=width(c,o,{font:F+'600',size:50});if(i===on){slab(c,x-34,y-48,w+44,104,SUN)}text(c,o,x,y+20,{font:F+(i===on?'700':'500'),size:50,fill:i===on?INK:GREY});x+=w+112})};
 row(290,'Your name');text(c,'Mahfuz',X+420,310,{font:F+'600',size:54,fill:INK});icon(c,'pen',X+420+width(c,'Mahfuz',{font:F+'600',size:54})+52,290,56,GREY);
 row(440,'Picture');pick(440,['Low','Medium','High'],1);
 row(590,'Smoothness');pick(590,['30','60'],0);
 row(740,'Look speed');{const x=X+420,w=470;c.fillStyle='#c9d4ce';rr(c,x,734,w,12,6);c.fill();c.fillStyle=GREEN;rr(c,x,734,w*.55,12,6);c.fill();c.fillStyle='#fff';c.save();c.shadowColor='rgba(16,36,29,.35)';c.shadowBlur=12;c.shadowOffsetY=3;c.beginPath();c.arc(x+w*.55,740,36,0,7);c.fill();c.restore()}
 text(c,'Credits',X,934,{font:F+'500',size:46,fill:GREY});text(c,'Privacy',X+250,934,{font:F+'500',size:46,fill:GREY});text(c,'Help',X+510,934,{font:F+'500',size:46,fill:GREY});
 phone(cv,'/home/user/w/C-settings.png')}
async function bigmap(){const cv=createCanvas(W,H),c=cv.getContext('2d');const k=1.75,cx=850,cz=905,px=x=>W/2+(x-cx)*k,py=z=>H/2-(z-cz)*k;c.fillStyle='#c2dda0';c.fillRect(0,0,W,H);
 map(c,cx,cz,k,W/2,H/2,{wood:'#9cc67c',trees:'#7fb064',treeShade:'#6b9c55',square:'#a9d186',road:'#fff',edge:'#93b07e',path:'#f4f0e3',house:'#cf8a69',shop:'#6f8396'});
 const lab=(s,x,z,size,col='#1c4a34',f='700')=>{c.save();c.font=`${size}px "${F+f}"`;c.textAlign='center';c.lineJoin='round';c.lineWidth=9;c.strokeStyle='rgba(255,255,255,.85)';c.strokeText(s,px(x),py(z));c.restore();text(c,s,px(x),py(z),{font:F+f,size,fill:col,align:'center'})};
 lab('Town square',1024,1034,40,INK);lab('Meadowbrook',600,770,44,INK);const L=(n,x,z)=>lab(n,x,z,33,'#2a5f3f','600');L('Old Oak Wood',690,960);L('Birch Dell',838,790);L('Poppy Meadow',742,628);L('Golden Meadow',1165,733);L('Beacon Hill',1345,1175);L('Pine Ridge',455,875);L('East Pines',1385,948);
 for(const [n,x,z] of [['Amina',1008,1006],['Daniel',1050,1010],['Omar',966,985],['Lucy',622,712]]){c.fillStyle='#fff';c.beginPath();c.arc(px(x),py(z),18,0,7);c.fill();c.fillStyle='#1d7f5c';c.beginPath();c.arc(px(x),py(z),12.5,0,7);c.fill();const left=n==='Omar'||n==='Amina';c.save();c.font='34px "Anek100-700"';c.textAlign=left?'right':'left';c.lineJoin='round';c.lineWidth=9;c.strokeStyle='rgba(255,255,255,.88)';const tx=px(x)+(left?-28:28),ty=py(z)+12;c.strokeText(n,tx,ty);c.fillStyle='#0f5a3c';c.fillText(n,tx,ty);c.restore()}
 c.save();c.translate(px(1024),py(975));c.rotate(.1);c.beginPath();c.moveTo(0,-34);c.lineTo(28,30);c.lineTo(0,15);c.lineTo(-28,30);c.closePath();c.lineJoin='round';c.lineWidth=11;c.strokeStyle=INK;c.stroke();c.fillStyle=SUN;c.fill();c.restore();
 disc(c,X+54,116,54,.62);icon(c,'back',X+52,116,62,'#fff');disc(c,W-230,H-126,62,.62);icon(c,'find',W-230,H-126,76,'#fff');
 phone(cv,'/home/user/w/C-map.png')}
async function drive(){const cv=createCanvas(W,H),c=cv.getContext('2d');const im=await loadImage('/home/user/w/cars/car-chase.png');c.imageSmoothingQuality='high';const h=720*W/1280;c.drawImage(im,0,-190,W,h);
 {const r=122,mx=X+r,my=52+r;c.save();c.beginPath();c.arc(mx,my,r,0,7);c.fillStyle='#a9cf86';c.fill();c.clip();map(c,964,1000,2,mx,my,{wood:'#86b768',square:'#8fc46c',road:'#fff',edge:'#8aa97a',path:'#f1ede0',house:'#c9805f',shop:'#7f8f9b'});c.restore();c.strokeStyle='#fff';c.lineWidth=7;c.beginPath();c.arc(mx,my,r,0,7);c.stroke();
  c.save();c.translate(mx,my);c.beginPath();c.moveTo(0,-20);c.lineTo(17,18);c.lineTo(0,9);c.lineTo(-17,18);c.closePath();c.lineJoin='round';c.lineWidth=7;c.strokeStyle=INK;c.stroke();c.fillStyle=SUN;c.fill();c.restore()}
 disc(c,W-230,116,54);icon(c,'menu',W-230,116,62,'#fff');disc(c,W-370,116,54);icon(c,'friends',W-370,115,66,'#fff');c.fillStyle=SUN;c.beginPath();c.arc(W-328,76,22,0,7);c.fill();text(c,'4',W-328,89,{font:F+'800',size:36,fill:INK,align:'center'});
 // steering: slide the thumb left and right
 {const x=430,y=850,w=440;c.fillStyle='rgba(12,34,27,.46)';rr(c,x-w/2,y-74,w,148,74);c.fill();c.save();c.translate(x-w/2+56,y);icon(c,'back',0,0,54,'#fff');c.restore();c.save();c.translate(x+w/2-56,y);c.scale(-1,1);icon(c,'back',0,0,54,'#fff');c.restore();c.fillStyle='rgba(255,255,255,.94)';c.beginPath();c.arc(x+34,y,62,0,7);c.fill()}
 {c.fillStyle='rgba(12,34,27,.5)';rr(c,2010,668,206,316,40);c.fill();icon(c,'gas',2113,826,210,'#fff');rr(c,1740,776,230,208,40);c.fillStyle='rgba(12,34,27,.5)';c.fill();icon(c,'brake',1855,880,190,'#fff')}
 disc(c,2162,560-10,62,.5);icon(c,'door',2162,549,82,'#fff');disc(c,1660-60,918,62,.5);icon(c,'horn',1598,918,80,'#fff');
 {const s='42';c.save();c.lineJoin='round';c.lineWidth=9;c.strokeStyle='rgba(10,28,22,.55)';c.textAlign='center';c.font=`92px "${F}800"`;c.strokeText(s,W/2,1012);c.restore();text(c,s,W/2,1012,{font:F+'800',size:92,align:'center'});c.save();c.lineJoin='round';c.lineWidth=7;c.strokeStyle='rgba(10,28,22,.55)';c.font=`36px "${F}600"`;c.strokeText('km/h',W/2+62,1010);c.restore();text(c,'km/h',W/2+62,1010,{font:F+'600',size:36})}
 phone(cv,'/home/user/w/C-drive.png')}
const all={join,friends,clothes,settings,bigmap,drive};if(require.main===module)(async()=>{for(const n of process.argv.length>2?process.argv.slice(2):Object.keys(all))await all[n]()})();
