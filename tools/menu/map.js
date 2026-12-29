const {fs}=require('./lib');const m=JSON.parse(fs.readFileSync('/home/claude/friendvale/Assets/_Friendvale/Data/World/map.json'));
// draws the real town around (cx,cz), north up, k pixels per metre
module.exports=(c,cx,cz,k,x0,y0,th)=>{const X=x=>x0+(x-cx)*k,Y=z=>y0-(z-cz)*k;
 const hw=m.town.square; const noise=(i,s)=>{const v=Math.sin(i*12.9898+s*78.233)*43758.5453;return v-Math.floor(v)};
 // a patch of land with the soft wavy edge it has in the game
 const patch=(l,grow)=>{const n=22,pts=[];for(let i=0;i<n;i++){const a=i/n*6.2832,r=(l.radius+grow)*(1+(noise(i,l.id)-.5)*.2);pts.push([X(l.x+Math.cos(a)*r),Y(l.z+Math.sin(a)*r)])}c.beginPath();for(let i=0;i<=n;i++){const p=pts[i%n],q=pts[(i+1)%n],mx=(p[0]+q[0])/2,my=(p[1]+q[1])/2;i?c.quadraticCurveTo(p[0],p[1],mx,my):c.moveTo(mx,my)}c.closePath();c.fill()};
 const kinds={wildflowers:'#d9d98e',drymeadow:'#d6d389',farmland:'#cfd98b',rockyhill:'#c3c9a4'};
 for(const l of m.lands){const wood=/wood|pine|birch/i.test(l.kind);c.fillStyle=wood?th.wood:kinds[l.kind]||th.wood;patch(l,wood?6:0)}
 if(th.trees)for(const l of m.lands)if(/wood|pine|birch/i.test(l.kind)){const n=Math.round(l.radius*l.radius/95);for(const pass of [0,1])for(let i=0;i<n;i++){const a=noise(i,l.id+7)*6.2832,r=Math.sqrt(noise(i,l.id+31))*(l.radius*.95),t=(2.6+noise(i,l.id+3)*2)*k,x=X(l.x+Math.cos(a)*r),y=Y(l.z+Math.sin(a)*r);c.fillStyle=pass?th.trees:th.treeShade;c.beginPath();c.arc(x+(pass?0:t*.22),y+(pass?0:t*.3),t,0,7);c.fill()}}
 c.fillStyle=th.square;c.fillRect(X(hw.x-hw.width/2),Y(hw.z+hw.depth/2),hw.width*k,hw.depth*k);
 c.lineCap='round';c.lineJoin='round';for(const pass of [0,1])for(const r of m.roads.filter(r=>r.built)){c.beginPath();r.points.forEach((p,i)=>i?c.lineTo(X(p.x),Y(p.z)):c.moveTo(X(p.x),Y(p.z)));c.lineWidth=(r.width+2+(pass?0:3.5))*k;c.strokeStyle=pass?th.road:th.edge;c.stroke()}
 c.strokeStyle=th.path;c.lineWidth=5*k;c.beginPath();c.moveTo(X(hw.x),Y(hw.z-hw.depth/2));c.lineTo(X(hw.x),Y(hw.z+hw.depth/2));c.moveTo(X(hw.x-hw.width/2),Y(hw.z));c.lineTo(X(hw.x+hw.width/2),Y(hw.z));c.stroke();
 for(const p of m.town.plots){c.save();c.translate(X(p.x),Y(p.z));c.rotate(p.yaw*Math.PI/180);c.fillStyle=/shop|hall|school|cafe|civic/.test(p.building)?th.shop:th.house;const w=Math.min(p.width*.62,17)*k,d=Math.min(p.depth*.4,11)*k;const back=-(p.setback+5.5)*k;c.fillRect(-w/2,-d/2+back,w,d);c.restore()}
};
