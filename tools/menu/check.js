// how white text and icons stand out: the lightest 10% of the picture under each of them, WCAG contrast
const {createCanvas,loadImage,W,H,fs}=require('./lib');const {side}=require('./a');
const lin=v=>{v/=255;return v<=.04045?v/12.92:((v+.055)/1.055)**2.4};
(async()=>{const go=async(img,f,areas)=>{const cv=createCanvas(W,H),c=cv.getContext('2d');c.drawImage(await loadImage(img),0,0);f&&f(c);for(const [n,x,y,w,h,over] of areas){if(over){c.fillStyle=over;c.fillRect(x,y,w,h)}const d=c.getImageData(x,y,w,h).data,l=[];for(let i=0;i<d.length;i+=4)l.push(.2126*lin(d[i])+.7152*lin(d[i+1])+.0722*lin(d[i+2]));l.sort((a,b)=>a-b);console.log(n,(1.05/(l[Math.floor(l.length*.9)]+.05)).toFixed(1),'median',(1.05/(l[l.length>>1]+.05)).toFixed(1))}};
await go('/home/user/w/s_menu.png',c=>side(c,1250,.8),[['Join',176,575,380,75],['Clothes',176,700,230,75],['Settings',176,820,260,75],['logo',176,84,430,195],['name',2040,75,230,60]]);
await go('/home/user/w/s_play.png',null,[['jump',2022,754,136,136,'rgba(12,34,27,.5)'],['crouch',1820,870,96,96,'rgba(12,34,27,.5)'],['menu',2150,85,62,62,'rgba(12,34,27,.46)']])})()
