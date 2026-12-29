const {createCanvas,loadImage,Path2D,W,H,text,width,rr,fs}=require('./lib');const M=require('./mark')();const {logo,SUN,INK}=require('./a');const phone=require('./phone');
const GREEN='#1B6B4A';
function appicon(c,x,y,s){c.save();rr(c,x,y,s,s,s*.225);c.clip();c.fillStyle=GREEN;c.fillRect(x,y,s,s);const v=M.v,h=236,k=s*.56/h,ox=x+(s-v.VW*k)/2,oy=y+s*.235;c.translate(ox,oy);c.scale(k,k);c.fillStyle='#fff';c.beginPath();[[0,0],[v.arm,0],[v.VW/2,h-74],[v.VW-v.arm,0],[v.VW,0],[v.VW-v.sl,h],[v.sl,h]].forEach((p,i)=>i?c.lineTo(...p):c.moveTo(...p));c.closePath();c.fill();c.fillStyle=SUN;c.beginPath();c.arc(v.VW/2,26,44,0,7);c.fill();c.restore()}
async function title(out){const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage('/home/user/w/s_title.png'),0,0);
 const w=860;c.save();c.shadowColor='rgba(40,20,20,.28)';c.shadowBlur=30;logo(c,(W-w)/2,80,w);c.restore();
 // loading: the middle line of a road fills up
 c.fillStyle='rgba(16,30,27,.62)';rr(c,W/2-486,960,972,58,8);c.fill();const n=14,dw=46,gap=20,tot=n*dw+(n-1)*gap,x0=(W-tot)/2,y=984;for(let i=0;i<n;i++){c.fillStyle=i<9?SUN:'rgba(255,255,255,.38)';c.fillRect(x0+i*(dw+gap),y,dw,10)}
 phone(cv,out)}
async function sheet(out){const cv=createCanvas(2400,1500),c=cv.getContext('2d');c.fillStyle=GREEN;c.fillRect(0,0,1500,1500);logo(c,200,494,1100);c.fillStyle='#fff';c.fillRect(1500,0,900,620);logo(c,1700,195,500,INK,'#F2B90F');
 const im=await loadImage('/home/user/w/s_play.png');c.save();c.beginPath();c.rect(1500,620,900,880);c.clip();c.fillStyle='#dfe7ea';c.fillRect(1500,620,900,880);c.restore();appicon(c,1620,800,400);appicon(c,2090,905,190);appicon(c,2090,1125,75);
 fs.writeFileSync(out,cv.toBuffer('image/png'))}
module.exports={appicon};
if(require.main===module)(async()=>{await title('/home/user/w/A-title.png');await sheet('/home/user/w/logo.png')})();
