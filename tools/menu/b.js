const {createCanvas,loadImage,Path2D,W,H,text,width,rr,fs}=require('./lib');const {logo,dots}=require('./a');const icon=require('./icons'),map=require('./map'),phone=require('./phone');
const BLUE='#1A4FA3',WHITE='#fff',INK='#12284f';
// an enamel plate: flat colour, thin line set in from the edge, a short shadow so it stands off the picture
function plate(c,x,y,w,h,o={}){const bg=o.bg||BLUE,ln=o.line||WHITE,r=o.r??20,i=o.inset??11;c.save();c.shadowColor='rgba(8,20,40,.38)';c.shadowBlur=22;c.shadowOffsetY=8;c.fillStyle=bg;rr(c,x,y,w,h,r);c.fill();c.restore();c.strokeStyle=ln;c.lineWidth=o.lw||4.5;rr(c,x+i,y+i,w-2*i,h-2*i,Math.max(r-i+2,4));c.stroke()}
function round(c,x,y,r){c.save();c.shadowColor='rgba(8,20,40,.38)';c.shadowBlur=22;c.shadowOffsetY=8;c.fillStyle=BLUE;c.beginPath();c.arc(x,y,r,0,7);c.fill();c.restore();c.strokeStyle=WHITE;c.lineWidth=Math.max(4,r*.055);c.beginPath();c.arc(x,y,r*.88,0,7);c.stroke()}
async function menu(out){const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/s_menu.png'),0,0);
 const x=170,w=690;let y=62;
 plate(c,x,y,w,318,{bg:WHITE,line:BLUE,r:30,inset:15,lw:7});logo(c,x+w/2-222,y+56,444,BLUE,null);y+=318+22;
 plate(c,x,y,w,156,{bg:'#F9C51E',line:INK,r:22});icon(c,'play',x+92,y+78,66,INK);text(c,'Play',x+172,y+107,{font:'Over-800',size:88,fill:INK});y+=156+18;
 for(const [i,s] of [['friends','Join a friend'],['shirt','Clothes'],['gear','Settings']]){plate(c,x,y,w,126);icon(c,i,x+92,y+63,74,WHITE);text(c,s,x+172,y+83,{font:'Over-700',size:60});y+=126+16}
 const n='Mahfuz',tw=width(c,n,{font:'Over-700',size:44});plate(c,W-150-tw-128,62,tw+128,92,{r:18,inset:9,lw:4});icon(c,'person',W-150-tw-78,108,50,WHITE);text(c,n,W-150-34,123,{font:'Over-700',size:44,align:'right'});
 phone(cv,out)}
async function play(out){const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/s_play.png'),0,0);
 {const x=170,y=52,s=250,k=2,mx=x+s/2,my=y+s/2;c.save();c.shadowColor='rgba(8,20,40,.38)';c.shadowBlur=22;c.shadowOffsetY=8;c.fillStyle=WHITE;rr(c,x,y,s,s,22);c.fill();c.restore();c.save();rr(c,x+9,y+9,s-18,s-18,14);c.clip();c.fillStyle='#cfe3ba';c.fillRect(x,y,s,s);map(c,1024,990,k,mx,my,{wood:'#a9cf8e',square:'#b6d99b',road:'#fff',edge:'#a8b8a0',path:'#f7f3e6',house:'#d8a083',shop:'#93a5bd'});c.restore();dots(c,mx,my,s/2,k,WHITE,BLUE);
  c.save();c.translate(mx,my);c.beginPath();c.moveTo(0,-20);c.lineTo(17,18);c.lineTo(0,9);c.lineTo(-17,18);c.closePath();c.lineJoin='round';c.lineWidth=9;c.strokeStyle=WHITE;c.stroke();c.fillStyle='#d7322b';c.fill();c.restore();
  plate(c,x,y+s+14,s,66,{r:12,inset:6,lw:3});text(c,'Town square',mx,y+s+14+44,{font:'Over-700',size:33,align:'center'})}
 {const y=116;round(c,W-230,y,58);icon(c,'menu',W-230,y,58,WHITE);round(c,W-376,y,58);icon(c,'friends',W-376,y-1,64,WHITE);c.fillStyle='#F9C51E';c.beginPath();c.arc(W-376+46,y-44,23,0,7);c.fill();text(c,'4',W-376+46,y-31,{font:'Over-800',size:36,fill:INK,align:'center'})}
 {const x=430,y=800;c.fillStyle='rgba(26,79,163,.20)';c.beginPath();c.arc(x,y,158,0,7);c.fill();c.strokeStyle=WHITE;c.lineWidth=9;c.beginPath();c.arc(x,y,154,0,7);c.stroke();round(c,x+10,y-84,66)}
 round(c,2090,822,106);icon(c,'jump',2090,822,130,WHITE);round(c,1862,920,76);icon(c,'crouch',1862,920,96,WHITE);
 for(const [s,x,y] of JSON.parse(fs.readFileSync('/home/user/w/tags.json'))){const tw=width(c,s,{font:'Over-700',size:30});c.fillStyle=BLUE;rr(c,x-tw/2-14,y-34,tw+28,46,8);c.fill();text(c,s,x,y,{font:'Over-700',size:30,align:'center'})}
 phone(cv,out)}
if(require.main===module)(async()=>{await menu('/home/user/w/B-menu.png');await play('/home/user/w/B-play.png')})();
module.exports={plate,round};
