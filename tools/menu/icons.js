// Friendvale's own icons, drawn from scratch on a 100-unit field centred on 0,0. One colour, round joints, heavy enough to read on grass and paving.
function st(c,w){c.lineWidth=w;c.lineCap='round';c.lineJoin='round'}
const L=(c,...p)=>{c.beginPath();c.moveTo(p[0],p[1]);for(let i=2;i<p.length;i+=2)c.lineTo(p[i],p[i+1]);c.stroke()};
const O=(c,x,y,r)=>{c.beginPath();c.arc(x,y,r,0,7);c.fill()};
const I={
 jump(c){O(c,7,-35,8.5);st(c,12);L(c,2,-15,-6,6);st(c,8.5);L(c,3,-17,20,-24,31,-37);L(c,0,-16,-15,-10,-25,-22);st(c,10);L(c,-5,7,13,10,9,27);L(c,-8,8,-18,22,-34,20);st(c,6);L(c,-16,42,20,42)},
 crouch(c){O(c,15,-20,9);st(c,13);L(c,3,-6,-14,13);st(c,8.5);L(c,5,-5,20,8,31,3);st(c,10);L(c,-14,15,8,14,2,34);L(c,2,34,12,34);L(c,-15,16,-3,24,-22,35)},
 friends(c){O(c,-14,-16,12.5);c.beginPath();c.moveTo(-38,28);c.bezierCurveTo(-38,8,-28,1,-14,1);c.bezierCurveTo(0,1,10,8,10,28);c.closePath();c.fill();O(c,19,-12,10);c.beginPath();c.moveTo(18,28);c.bezierCurveTo(18,16,15,8,9,2);c.bezierCurveTo(26,-1,39,7,39,28);c.closePath();c.fill()},
 menu(c){st(c,9);L(c,-26,-15,26,-15);L(c,-26,15,26,15)},
 play(c){c.beginPath();c.moveTo(-18,-28);c.lineTo(30,0);c.lineTo(-18,28);c.closePath();st(c,8);c.fill();c.stroke()},
 shirt(c){c.beginPath();c.moveTo(-14,-32);c.quadraticCurveTo(0,-20,14,-32);c.lineTo(38,-20);c.lineTo(30,0);c.lineTo(20,-4);c.lineTo(20,34);c.lineTo(-20,34);c.lineTo(-20,-4);c.lineTo(-30,0);c.lineTo(-38,-20);c.closePath();st(c,5);c.fill();c.stroke()},
 gear(c){c.beginPath();const n=8;for(let i=0;i<n;i++){const a=i/n*Math.PI*2-Math.PI/2,w=Math.PI/n;for(const [k,r] of [[-.62,27],[-.42,37],[.42,37],[.62,27]])c.lineTo(Math.cos(a+k*w)*r,Math.sin(a+k*w)*r)}c.closePath();c.moveTo(12,0);c.arc(0,0,12,0,7,true);st(c,3);c.fill('evenodd');},
 back(c){st(c,10);L(c,10,-24,-14,0,10,24)},
 person(c){O(c,0,-17,14);c.beginPath();c.moveTo(-27,32);c.bezierCurveTo(-27,10,-16,3,0,3);c.bezierCurveTo(16,3,27,10,27,32);c.closePath();c.fill()},
 share(c){st(c,9);L(c,-30,0,-30,30,30,30,30,0);L(c,0,14,0,-32);L(c,-17,-16,0,-33,17,-16)},
 close(c){st(c,9);L(c,-20,-20,20,20);L(c,20,-20,-20,20)},
 erase(c){c.beginPath();c.moveTo(-40,0);c.lineTo(-16,-26);c.lineTo(38,-26);c.lineTo(38,26);c.lineTo(-16,26);c.closePath();st(c,6);c.stroke();st(c,7);L(c,-3,-11,19,11);L(c,19,-11,-3,11)},
 pen(c){c.save();c.rotate(Math.PI/4);c.fillRect(-8,-38,16,12);c.fillRect(-8,-22,16,42);c.beginPath();c.moveTo(-8,24);c.lineTo(8,24);c.lineTo(0,40);c.closePath();c.fill();c.restore()},
 find(c){st(c,8);c.beginPath();c.arc(0,0,22,0,7);c.stroke();O(c,0,0,8);for(const [x,y] of [[0,-1],[0,1],[1,0],[-1,0]])L(c,x*22,y*22,x*36,y*36)},
 door(c){st(c,7);c.beginPath();c.moveTo(-26,32);c.lineTo(-26,4);c.lineTo(-6,-30);c.lineTo(22,-30);c.lineTo(22,32);c.closePath();c.stroke();c.beginPath();c.moveTo(-15,2);c.lineTo(-1,-20);c.lineTo(12,-20);c.lineTo(12,2);c.closePath();c.fill();st(c,7);L(c,2,15,12,15)},
 horn(c){O(c,-30,10,13);st(c,8);c.beginPath();c.moveTo(-20,6);c.lineTo(2,2);c.stroke();c.beginPath();c.moveTo(-2,-3);c.quadraticCurveTo(16,-5,24,-24);c.lineTo(24,26);c.quadraticCurveTo(16,8,-2,8);c.closePath();st(c,5);c.fill();c.stroke();st(c,6);L(c,34,-20,42,-26);L(c,36,1,45,1);L(c,34,22,42,28)},
 gas(c){c.beginPath();c.roundRect(-19,-42,38,84,9);c.moveTo(-10,-30);for(const y of [-28,-12,4,20]){c.rect(-10,y,20,7)}c.fill('evenodd')},
 brake(c){c.beginPath();c.roundRect(-34,-26,68,52,9);for(const x of [-23,-9,5,19]){c.rect(x-1,-16,7,32)}c.fill('evenodd')},
 heart(c){c.beginPath();c.moveTo(0,-18);c.bezierCurveTo(6,-33,38,-38,38,-8);c.bezierCurveTo(38,12,14,26,0,38);c.bezierCurveTo(-14,26,-38,12,-38,-8);c.bezierCurveTo(-38,-38,-6,-33,0,-18);c.closePath();c.fill()},
 lock(c){c.beginPath();c.roundRect(-24,-6,48,40,7);c.fill();st(c,8);c.beginPath();c.moveTo(-14,-8);c.lineTo(-14,-18);c.arc(0,-18,14,Math.PI,0);c.lineTo(14,-8);c.stroke()},
 car(c){c.beginPath();c.moveTo(-27,-8);c.lineTo(-19,-27);c.quadraticCurveTo(-17,-31,-12,-31);c.lineTo(12,-31);c.quadraticCurveTo(17,-31,19,-27);c.lineTo(27,-8);c.closePath();st(c,7);c.stroke();c.beginPath();c.roundRect(-38,-10,76,32,9);c.moveTo(-18,6);c.arc(-25,6,6,0,7,true);c.moveTo(31,6);c.arc(25,6,6,0,7,true);c.fill('evenodd');c.beginPath();c.roundRect(-34,18,15,17,4);c.roundRect(19,18,15,17,4);c.fill()},
};
module.exports=(c,name,x,y,size,col)=>{c.save();c.translate(x,y);c.scale(size/100,size/100);c.fillStyle=c.strokeStyle=col;I[name](c);c.restore()};
