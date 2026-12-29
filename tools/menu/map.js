const {fs}=require('./lib');const m=JSON.parse(fs.readFileSync('/home/claude/friendvale/Assets/_Friendvale/Data/World/map.json'));
// draws the real town around (cx,cz), north up, k pixels per metre
module.exports=(c,cx,cz,k,x0,y0,th)=>{const X=x=>x0+(x-cx)*k,Y=z=>y0-(z-cz)*k;
 const hw=m.town.square; c.fillStyle=th.wood;for(const l of m.lands)if(/wood|forest|pine|birch|spruce/i.test(l.kind)){c.beginPath();c.arc(X(l.x),Y(l.z),l.radius*k,0,7);c.fill()}
 c.fillStyle=th.square;c.fillRect(X(hw.x-hw.width/2),Y(hw.z+hw.depth/2),hw.width*k,hw.depth*k);
 c.lineCap='round';c.lineJoin='round';for(const pass of [0,1])for(const r of m.roads.filter(r=>r.built)){c.beginPath();r.points.forEach((p,i)=>i?c.lineTo(X(p.x),Y(p.z)):c.moveTo(X(p.x),Y(p.z)));c.lineWidth=(r.width+2+(pass?0:3.5))*k;c.strokeStyle=pass?th.road:th.edge;c.stroke()}
 c.strokeStyle=th.path;c.lineWidth=5*k;c.beginPath();c.moveTo(X(hw.x),Y(hw.z-hw.depth/2));c.lineTo(X(hw.x),Y(hw.z+hw.depth/2));c.moveTo(X(hw.x-hw.width/2),Y(hw.z));c.lineTo(X(hw.x+hw.width/2),Y(hw.z));c.stroke();
 for(const p of m.town.plots){c.save();c.translate(X(p.x),Y(p.z));c.rotate(p.yaw*Math.PI/180);c.fillStyle=/shop|hall|school|cafe|civic/.test(p.building)?th.shop:th.house;const w=Math.min(p.width*.62,17)*k,d=Math.min(p.depth*.4,11)*k;c.fillRect(-w/2,-d/2,w,d);c.restore()}
};
