// Friendvale's own lettering, drawn from scratch. Returns an SVG path; units: total width = 1000.
function mark(){
 const S=64, B=52, g=15, H1=196, H2=236, LG=20; let d=''; const f=n=>+n.toFixed(2);
 const poly=p=>{d+='M'+p.map(q=>f(q[0])+' '+f(q[1])).join('L')+'Z'};
 const total=1000; // widths of the first row
 const w1={F:140,R:172,I:S,E:144,N:186}; let used=Object.values(w1).reduce((a,b)=>a+b)+5*g; w1.D=total-used; let x=0;
 const T=0,b=H1, m=(b-B)/2+2;
 // F
 poly([[x,T],[x+w1.F,T],[x+w1.F,B],[x+S,B],[x+S,m+4],[x+w1.F-14,m+4],[x+w1.F-14,m+4+B-6],[x+S,m+4+B-6],[x+S,b],[x,b]]);x+=w1.F+g;
 // R
 {const w=w1.R,r=56,bw=w-4,h=124; d+=`M${x} ${T}H${f(x+bw-r)}A${r} ${r} 0 0 1 ${f(x+bw)} ${r}V${h-r}Q${f(x+bw)} ${h-14} ${f(x+bw-36)} ${h-4}L${f(x+w+2)} ${b}H${f(x+w-66)}L${f(x+w-104)} ${h}H${x+S}V${b}H${x}Z`;
  const r2=16; d+=`M${x+S} ${B-4}V${h-46}H${f(x+bw-S-r2)}A${r2} ${f((h-46-B+4)/2)} 0 0 0 ${f(x+bw-S-r2)} ${B-4}Z`; x+=w+g}
 // I
 poly([[x,T],[x+S,T],[x+S,b],[x,b]]);x+=S+g;
 const E=(x,y,w,h,B,mid)=>{const mm=(h-mid)/2; poly([[x,y],[x+w,y],[x+w,y+B],[x+S,y+B],[x+S,y+mm],[x+w-10,y+mm],[x+w-10,y+mm+mid],[x+S,y+mm+mid],[x+S,y+h-B],[x+w,y+h-B],[x+w,y+h],[x,y+h]])};
 E(x,T,w1.E,H1,49,44);x+=w1.E+g;
 // N
 {const w=w1.N,s=60; poly([[x,T],[x+s+6,T],[x+w-s,b-88],[x+w-s,T],[x+w,T],[x+w,b],[x+w-s-6,b],[x+s,88],[x+s,b],[x,b]]);x+=w+g}
 // D
 {const w=total-x,r=80; d+=`M${f(x)} ${T}H${f(total-r)}A${r} ${r} 0 0 1 ${total} ${r}V${b-r}A${r} ${r} 0 0 1 ${f(total-r)} ${b}H${f(x)}Z`; const i=22; d+=`M${f(x+S)} ${B-3}V${b-B+3}H${f(total-S-i)}A${i} ${i} 0 0 0 ${total-S} ${f(b-B+3-i)}V${f(B-3+i)}A${i} ${i} 0 0 0 ${f(total-S-i)} ${B-3}Z`}
 // second row: V and A share one slope, so the space between them is a straight road
 const y=H1+LG,Y=y+H2; const VW=318,foot=84,arm=82; const sl=(VW-foot)/2; // horizontal run of a slope
 poly([[0,y],[arm,y],[VW/2,Y-74],[VW-arm,y],[VW,y],[VW-sl,Y],[sl,Y]]);
 const ax=VW-sl+g*1.22, AW=318; const top=ax+sl;
 poly([[top,y],[top+foot,y],[ax+AW,Y],[ax+AW-arm-2,Y],[ax+AW-arm-2-18,Y-42],[ax+arm+2+18,Y-42],[ax+arm+2,Y],[ax,Y]]);
 {const cx=ax+AW/2,base=Y-42-48; const k=(sl)/H2; const hw=34; d+=`M${f(cx)} ${f(y+70)}L${f(cx-hw)} ${f(base)}H${f(cx+hw)}Z`}
 const lx=ax+AW+g-2,rest=total-lx-g,LW=rest*.485; poly([[lx,y],[lx+S+4,y],[lx+S+4,Y-56],[lx+LW,Y-56],[lx+LW,Y],[lx,Y]]);
 const ex=lx+LW+g; {const S0=S+4,w=total-ex,h=H2,BB=56,mid=50,mm=(h-mid)/2; poly([[ex,y],[ex+w,y],[ex+w,y+BB],[ex+S0,y+BB],[ex+S0,y+mm],[ex+w-10,y+mm],[ex+w-10,y+mm+mid],[ex+S0,y+mm+mid],[ex+S0,y+h-BB],[ex+w,y+h-BB],[ex+w,Y],[ex,Y]])}
 return {d,w:total,h:Y,sun:{x:VW/2,y:y+34,r:34},v:{y,Y,VW,arm,sl,foot}};
}
module.exports=mark;
