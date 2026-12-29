// The app's icon: whole (older phones), and as two layers that Android cuts into its own shape. node icon.js <folder>
const {createCanvas,fs}=require('./lib');const v=require('./mark')().v;const out=process.argv[2]+'/';
function draw(s,back,size,name){const cv=createCanvas(s,s),c=cv.getContext('2d');if(back){c.fillStyle='#1B6B4A';c.fillRect(0,0,s,s)}
 if(size){const h=236,k=s*size/h;c.translate((s-v.VW*k)/2,(s-(h-18)*k)/2-18*k+9*k);c.scale(k,k);c.fillStyle='#fff';c.beginPath();[[0,0],[v.arm,0],[v.VW/2,h-74],[v.VW-v.arm,0],[v.VW,0],[v.VW-v.sl,h],[v.sl,h]].forEach((p,i)=>i?c.lineTo(...p):c.moveTo(...p));c.closePath();c.fill();c.fillStyle='#FFD03A';c.beginPath();c.arc(v.VW/2,26,44,0,7);c.fill()}
 fs.writeFileSync(out+name+'.png',cv.toBuffer('image/png'))}
draw(512,true,.56,'whole');draw(432,true,0,'back');draw(432,false,.335,'front');
