const {createCanvas,loadImage,GlobalFonts,Path2D}=require('@napi-rs/canvas');const fs=require('fs');
for(const f of fs.readdirSync(__dirname+'/../fonts')) GlobalFonts.registerFromPath(__dirname+'/../fonts/'+f, f.replace(/\.ttf$/,''));
const W=2412,H=1080;
function text(c,s,x,y,o={}){const{font='Anek100-600',size=48,fill='#fff',track=0,align='left',base='alphabetic',alpha=1}=o;c.save();c.font=`${size}px "${font}"`;c.letterSpacing=(track*size)+'px';c.textAlign=align;c.textBaseline=base;c.globalAlpha*=alpha;c.fillStyle=fill;
 if(o.shade){c.shadowColor=o.shade;c.shadowBlur=o.blur||18;c.shadowOffsetY=o.dy||2;}c.fillText(s,x,y);const w=c.measureText(s).width;c.restore();return w}
function width(c,s,o){c.save();c.font=`${o.size}px "${o.font}"`;c.letterSpacing=((o.track||0)*o.size)+'px';const w=c.measureText(s).width;c.restore();return w}
function rr(c,x,y,w,h,r){c.beginPath();c.roundRect(x,y,w,h,r)}
module.exports={createCanvas,loadImage,Path2D,W,H,text,width,rr,fs}
