const {createCanvas,loadImage,Path2D,W,H,text,width,rr,fs}=require('./lib');const M=require('./mark')();const icon=require('./icons'),map=require('./map'),phone=require('./phone');
const INK='#10241d',SUN='#FFD03A',WHITE='#fff',P=new Path2D(M.d);
const logo=(c,x,y,w,col=WHITE,sun=SUN)=>{const s=w/M.w;c.save();c.translate(x,y);c.scale(s,s);c.fillStyle=col;c.fill(P,'evenodd');if(sun){c.fillStyle=sun;c.beginPath();c.arc(M.sun.x,M.sun.y,M.sun.r,0,7);c.fill()}c.restore()};
const ease=t=>t*t*(3-2*t);
function side(c,w,a){const g=c.createLinearGradient(0,0,w,0);for(let i=0;i<=16;i++)g.addColorStop(i/16,`rgba(10,32,24,${(a*(1-ease(i/16))).toFixed(3)})`);c.fillStyle=g;c.fillRect(0,0,w,H)}
const K=(M.v.sl)/236; // the slope of the V
async function menu(out){const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/s_menu.png'),0,0);side(c,1250,.8);
 const x=176; logo(c,x,84,430);
 const y=352,h=150,w=640; c.fillStyle=SUN;c.beginPath();c.moveTo(0,y);c.lineTo(w+h*K,y);c.lineTo(w,y+h);c.lineTo(0,y+h);c.closePath();c.fill();
 text(c,'Play',x-4,y+112,{font:'Anek100-800',size:124,fill:INK,track:-.01});
 let yy=632;for(const s of ['Join a friend','Clothes','Settings']){text(c,s,x,yy,{font:'Anek100-600',size:70});yy+=124}
 // who is playing
 const n='Mahfuz';const tw=width(c,n,{font:'Anek100-600',size:46});const ph=108,pw=tw+150,px=W-176-pw;c.fillStyle='rgba(12,34,27,.56)';rr(c,px,62,pw,ph,54);c.fill();icon(c,'person',px+62,115,58,WHITE);text(c,n,px+104,131,{font:'Anek100-600',size:46});
 phone(cv,out);return cv}
const disc=(c,x,y,r,a=.46,col='12,34,27')=>{c.fillStyle=`rgba(${col},${a})`;c.beginPath();c.arc(x,y,r,0,7);c.fill()};
function tag(c,s,x,y){c.save();c.font='36px "Anek100-700"';c.textAlign='center';c.lineJoin='round';c.lineWidth=8;c.strokeStyle='rgba(10,28,22,.62)';c.strokeText(s,x,y);c.restore();text(c,s,x,y,{font:'Anek100-700',size:36,align:'center',shade:'rgba(8,24,18,.75)',blur:10,dy:1})}
// friends on the map at their true places; one further away waits at the rim
function dots(c,mx,my,r,k,ring='#fff',fill='#1d7f5c'){for(const [fx,fz] of [[1025.7,995.2],[1022.4,996.5],[1025.3,999.5],[975,1016]]){let x=(fx-1024)*k,y=-(fz-990)*k;const l=Math.hypot(x,y),q=l>r-20?(r-20)/l:1;x*=q;y*=q;c.fillStyle=ring;c.beginPath();c.arc(mx+x,my+y,12,0,7);c.fill();c.fillStyle=fill;c.beginPath();c.arc(mx+x,my+y,8,0,7);c.fill()}}
async function play(out){const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/s_play.png'),0,0);
 // map
 {const r=122,mx=176+r,my=52+r;c.save();c.beginPath();c.arc(mx,my,r,0,7);c.fillStyle='#a9cf86';c.fill();c.clip();map(c,1024,990,2,mx,my,{wood:'#86b768',square:'#8fc46c',road:'#fff',edge:'#8aa97a',path:'#f1ede0',house:'#c9805f',shop:'#7f8f9b'});c.restore();
  c.strokeStyle=WHITE;c.lineWidth=7;c.beginPath();c.arc(mx,my,r,0,7);c.stroke();
  dots(c,mx,my,r,2);
  c.save();c.translate(mx,my);c.fillStyle=INK;c.beginPath();c.moveTo(0,-20);c.lineTo(17,18);c.lineTo(0,9);c.lineTo(-17,18);c.closePath();c.lineWidth=7;c.lineJoin='round';c.strokeStyle=INK;c.stroke();c.fillStyle=SUN;c.fill();c.restore()}
 // friends, menu
 {const y=116;disc(c,W-176-54,y,54);icon(c,'menu',W-230,y,62,WHITE);disc(c,W-176-54-140,y,54);icon(c,'friends',W-370,y-1,66,WHITE);c.fillStyle=SUN;c.beginPath();c.arc(W-370+42,y-40,22,0,7);c.fill();text(c,'4',W-370+42,y-27,{font:'Anek100-800',size:36,fill:INK,align:'center'})}
 // stick
 {const x=430,y=800;c.fillStyle='rgba(12,34,27,.22)';c.beginPath();c.arc(x,y,158,0,7);c.fill();c.strokeStyle='rgba(255,255,255,.8)';c.lineWidth=5;c.beginPath();c.arc(x,y,156,0,7);c.stroke();c.fillStyle='rgba(255,255,255,.94)';c.beginPath();c.arc(x+10,y-84,64,0,7);c.fill()}
 // jump, crouch
 disc(c,2090,822,102,.5);icon(c,'jump',2090,822,136,WHITE);disc(c,1868,918,70,.5);icon(c,'crouch',1868,918,96,WHITE);
 for(const [s,x,y] of JSON.parse(fs.readFileSync('/home/user/w/tags.json')))tag(c,s,x,y);
 phone(cv,out);return cv}
module.exports={dots,menu,play,logo,side,disc,INK,SUN,K};
if(require.main===module)(async()=>{await menu('/home/user/w/A-menu.png');await play('/home/user/w/A-play.png')})();
