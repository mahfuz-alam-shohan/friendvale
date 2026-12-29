// the test phone's own shape: 2412x1080, round corners, camera hole in the middle of the left edge
const {createCanvas,W,H,rr,fs}=require('./lib');
module.exports=(screen,out)=>{const m=26,p=46,cv=createCanvas(W+2*(m+p),H+2*(m+p)),c=cv.getContext('2d');c.fillStyle='#e9ecea';c.fillRect(0,0,cv.width,cv.height);
 c.save();c.shadowColor='rgba(20,30,28,.35)';c.shadowBlur=40;c.shadowOffsetY=10;c.fillStyle='#17191a';rr(c,p,p,W+2*m,H+2*m,142);c.fill();c.restore();
 c.save();rr(c,m+p,m+p,W,H,118);c.clip();c.drawImage(screen,m+p,m+p);c.fillStyle='#050606';c.beginPath();c.arc(m+p+70,m+p+540,33,0,7);c.fill();c.restore();
 fs.writeFileSync(out,cv.toBuffer('image/png'))};
