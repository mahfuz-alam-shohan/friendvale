// Makes the one sheet all screens are drawn from: every letter, icon and the logo as distances to their edge, so they are sharp at any size.
// usage: node sheet.js <out folder>   writes sheet.png (one grey channel) and sheet.json (places, widths, pairs)
const {createCanvas,Path2D,GlobalFonts,fs}=require('./lib');const M=require('./mark')();const icon=require('./icons');
const out=process.argv[2]||'.',UP=6,SPREAD=6,PAD=SPREAD+1,WIDE=2048;
// distance to the nearest pixel that is on (squared), Felzenszwalb
function edt1(f,n,d,v,z){let k=0;v[0]=0;z[0]=-1e20;z[1]=1e20;for(let q=1;q<n;q++){let s=((f[q]+q*q)-(f[v[k]]+v[k]*v[k]))/(2*q-2*v[k]);while(s<=z[k]){k--;s=((f[q]+q*q)-(f[v[k]]+v[k]*v[k]))/(2*q-2*v[k])}k++;v[k]=q;z[k]=s;z[k+1]=1e20}k=0;for(let q=0;q<n;q++){while(z[k+1]<q)k++;d[q]=(q-v[k])*(q-v[k])+f[v[k]]}}
function edt(g,w,h){const n=Math.max(w,h),f=new Float64Array(n),d=new Float64Array(n),v=new Int32Array(n),z=new Float64Array(n+1);for(let x=0;x<w;x++){for(let y=0;y<h;y++)f[y]=g[y*w+x];edt1(f,h,d,v,z);for(let y=0;y<h;y++)g[y*w+x]=d[y]}for(let y=0;y<h;y++){for(let x=0;x<w;x++)f[x]=g[y*w+x];edt1(f,w,d,v,z);for(let x=0;x<w;x++)g[y*w+x]=d[x]}return g}
function distances(draw,w,h){const W=w*UP,H=h*UP,cv=createCanvas(W,H),c=cv.getContext('2d');c.scale(UP,UP);c.fillStyle=c.strokeStyle='#fff';draw(c);const p=c.getImageData(0,0,W,H).data,a=new Float64Array(W*H),b=new Float64Array(W*H);for(let i=0;i<W*H;i++){const on=p[i*4+3]>127;a[i]=on?0:1e12;b[i]=on?1e12:0}edt(a,W,H);edt(b,W,H);
 const o=new Uint8Array(w*h);for(let y=0;y<h;y++)for(let x=0;x<w;x++){let s=0;const cx=x*UP+UP/2,cy=y*UP+UP/2;for(const [i,j] of [[-1,-1],[0,-1],[-1,0],[0,0]]){const k=(cy+j)*W+cx+i;s+=Math.sqrt(b[k])-Math.sqrt(a[k])+(b[k]>0?-.5:.5)}s/=4*UP;o[y*w+x]=Math.max(0,Math.min(255,Math.round(255*(.5+s/(2*SPREAD)))))}return o}
const range=(a,b)=>Array.from({length:b-a+1},(_,i)=>String.fromCharCode(a+i));
const basic=[...range(32,126),'’','“','”','–','·','…'],cover=JSON.parse(fs.readFileSync(__dirname+'/../cover.json')),main=new Set(cover.main),ext=new Set(cover.ext),latin=range(0xA1,0x17E).filter(c=>{const k=c.charCodeAt(0);return k!==0xAD&&(main.has(k)||ext.has(k))});
const faces=[['Anek100-800',88,basic],['Anek100-600',60,[...basic,...latin]],['Anek100-500',48,basic]];
const items=[],json={spread:SPREAD,faces:[],icons:[]};const probe=createCanvas(10,10).getContext('2d');
for(const [font,size,chars] of faces){const f={name:font.split('-')[1],size,glyphs:[],pairs:[]};probe.font=`${size}px "${font}"`;const wide={};
 for(const ch of chars){const own=main.has(ch.codePointAt(0))?font:'AnekExt-600';probe.font=`${size}px "${own}"`;const m=probe.measureText(ch);wide[ch]=m.width;const x0=Math.floor(-m.actualBoundingBoxLeft)-PAD,y0=Math.floor(-m.actualBoundingBoxAscent)-PAD,x1=Math.ceil(m.actualBoundingBoxRight)+PAD,y1=Math.ceil(m.actualBoundingBoxDescent)+PAD;const g={c:ch.codePointAt(0),x:0,y:0,w:0,h:0,ox:x0,oy:y0,a:+m.width.toFixed(2)};if(ch.trim()&&x1-x0>2*PAD){g.w=x1-x0;g.h=y1-y0;items.push({g,w:g.w,h:g.h,draw:c=>{c.font=`${size}px "${own}"`;c.fillText(ch,-x0,-y0)}})}f.glyphs.push(g)}
 probe.font=`${size}px "${font}"`;const ascii=basic.filter(c=>/[A-Za-z0-9.,'’-]/.test(c));for(const a of ascii)for(const b of ascii){const k=probe.measureText(a+b).width-wide[a]-wide[b];if(Math.abs(k)>size*.012)f.pairs.push({a:a.charCodeAt(0),b:b.charCodeAt(0),k:+k.toFixed(2)})}
 json.faces.push(f)}
const add=(name,w,h,draw)=>{const g={name,x:0,y:0,w:w+2*PAD,h:h+2*PAD,iw:w,ih:h};json.icons.push(g);items.push({g,w:g.w,h:g.h,draw:c=>{c.translate(PAD,PAD);draw(c)}})};
add('logo',900,Math.round(900*M.h/M.w),c=>{c.scale(.9,.9);c.fill(new Path2D(M.d),'evenodd')});
add('disc',128,128,c=>{c.beginPath();c.arc(64,64,64,0,7);c.fill()});
for(const n of ['jump','crouch','friends','menu','person','back','share','close','erase','pen','find','door','horn','gas','brake','car','heart'])add(n,n==='jump'||n==='crouch'?136:100,n==='jump'||n==='crouch'?136:100,function(s){return c=>icon(c,n,s/2,s/2,s,'#fff')}(n==='jump'||n==='crouch'?136:100));
add('arrow',72,72,c=>{c.translate(36,36);c.beginPath();c.moveTo(0,-32);c.lineTo(27,29);c.lineTo(0,14);c.lineTo(-27,29);c.closePath();c.fill()});
// shelves, tallest first
items.sort((a,b)=>b.h-a.h||b.w-a.w);let x=0,y=0,row=0;for(const i of items){if(x+i.w>WIDE){x=0;y+=row;row=0}i.x=i.g.x=x;i.y=i.g.y=y;x+=i.w;row=Math.max(row,i.h)}let tall=y+row;
// a full patch for plain areas
if(x+12>WIDE){x=0;y=tall;tall+=12}json.full={x:x+6,y:y+6};tall=Math.ceil(tall/4)*4;json.w=WIDE;json.h=tall;
const all=new Uint8Array(WIDE*tall);for(const i of items){const d=distances(i.draw,i.w,i.h);for(let r=0;r<i.h;r++)all.set(d.subarray(r*i.w,(r+1)*i.w),(i.y+r)*WIDE+i.x)}
for(let r=0;r<12;r++)for(let q=0;q<12;q++)all[(y+r)*WIDE+x+q]=255;
fs.writeFileSync(out+'/sheet.raw',all);fs.writeFileSync(out+'/sheet.json',JSON.stringify(json));console.log(WIDE,tall,items.length,json.faces.map(f=>f.pairs.length));
