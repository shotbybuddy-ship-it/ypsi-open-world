// The city map: painted once from the real map data, then panned and zoomed for the minimap and the full map.
import * as W from './world.js'; const {D}=W;
let base,S=1.6; // base image scale, pixels per metre
const px=(x,z)=>[(x-W.BOUNDS.x0)*S,(z-W.BOUNDS.z0)*S];
const INK='#20261f',LAND='#d9d5c8',LOT='#cbc7ba',PARK='#a8bf93',WATER='#7fa6b8',ROAD='#fbfaf5',MAIN='#f6df9f',CASE='#a9a393',HOME='#bdb3a2',SHOP='#a5654f';
const pretty=n=>n.replace(/^(.*) (St|Ave) ([NSEW])$/,'$3 $1 $2');
function paint(){
  const c=base=document.createElement('canvas');c.width=(W.BOUNDS.x1-W.BOUNDS.x0)*S;c.height=(W.BOUNDS.z1-W.BOUNDS.z0)*S;const g=c.getContext('2d');
  const path=(p,close)=>{g.beginPath();p.forEach((q,i)=>g[i?'lineTo':'moveTo'](...px(...q)));close&&g.closePath()},line=(p,w,s)=>{path(p);g.lineWidth=w*S;g.strokeStyle=s;g.lineCap=g.lineJoin='round';g.stroke()},fill=(p,f)=>{path(p,1);g.fillStyle=f;g.fill()};
  g.fillStyle=LAND;g.fillRect(0,0,c.width,c.height);for(const p of D.parks)fill(p.p,PARK);fill([...D.west,...D.east.slice().reverse()],WATER);for(const p of D.trails)line(p,2.2,'#f0ead8');
  const R=D.roads.slice().sort((a,b)=>b.nfc-a.nfc);for(const r of R)line(r.p,r.w+3,CASE);for(const r of R)line(r.p,r.w+.4,r.nfc&&r.nfc<=4?MAIN:ROAD);
  for(const b of D.bridges)if(b.k=='road')line([b.a,b.b],b.road+.4,MAIN);
  for(const b of D.buildings)fill(b.p,b.nr?SHOP:HOME);
  for(const p of D.rail){line(p,1.6,INK);g.setLineDash([1.5*S,5*S]);line(p,5.5,INK);g.setLineDash([])}}
// street names are drawn live so they stay readable at any zoom
let labels=null;function makeLabels(){const by={};for(const r of D.roads){if(!r.n)continue;(by[r.n]??=[]).push(r)}labels=[];for(const n in by){let last=[];for(const r of by[n].sort((a,b)=>len(b.p)-len(a.p))){const L=len(r.p);if(L<55)continue;const m=mid(r.p);if(last.some(q=>Math.hypot(q[0]-m[0],q[1]-m[1])<330))continue;last.push(m);let a=m[2];if(a>Math.PI/2)a-=Math.PI;if(a<-Math.PI/2)a+=Math.PI;if(m[0]<W.BOUNDS.x0+40||m[0]>W.BOUNDS.x1-40||m[1]<W.BOUNDS.z0+30||m[1]>W.BOUNDS.z1-30)continue;labels.push({t:pretty(n),x:m[0],z:m[1],a,k:r.nfc&&r.nfc<=4?0:1})}}}
const len=p=>{let s=0;for(let i=1;i<p.length;i++)s+=Math.hypot(p[i][0]-p[i-1][0],p[i][1]-p[i-1][1]);return s};
const mid=p=>{let h=len(p)/2;for(let i=1;i<p.length;i++){const dx=p[i][0]-p[i-1][0],dz=p[i][1]-p[i-1][1],l=Math.hypot(dx,dz);if(h<=l||i==p.length-1){const t=Math.min(1,h/(l||1));return[p[i-1][0]+dx*t,p[i-1][1]+dz*t,Math.atan2(dz,dx)]}h-=l}};
const BIG=[['Riverside Park',-150,270],['Frog Island',-128,-150],['Depot Town',30,2],['Downtown',-330,560],['Eastern Michigan University',-1090,-330],['Water Tower',-1206,57]];
/* view: {x,z centre in metres, zoom px per metre, rot radians (turns the map so your heading points up)} */
export function drawMap(c,v,{pl,found,big=false,t=0,spots=[]}){
  if(!base)paint();if(!labels)makeLabels();const g=c.getContext('2d'),w=c.width,h=c.height,k=v.zoom;g.setTransform(1,0,0,1,0,0);g.fillStyle=LAND;g.fillRect(0,0,w,h);
  g.translate(w/2,h/2);g.rotate(v.rot||0);g.scale(k/S,k/S);const [bx,bz]=px(v.x,v.z);g.imageSmoothingQuality='high';g.drawImage(base,-bx,-bz);g.setTransform(1,0,0,1,0,0);
  const cr=Math.cos(v.rot||0),sr=Math.sin(v.rot||0),at=(x,z)=>{const a=(x-v.x)*k,b=(z-v.z)*k;return[w/2+a*cr-b*sr,h/2+a*sr+b*cr]},on=(a,b,m=30)=>a>-m&&b>-m&&a<w+m&&b<h+m;
  const U=(big?1:1)*(devicePixelRatio>1.4?2:1); // canvas pixels per CSS pixel
  g.textAlign='center';g.textBaseline='middle';g.lineJoin='round';const boxes=[];
  const text=(s,x,y,size,a,col,halo)=>{g.font=`600 ${size*U}px Public, sans-serif`;const tw=g.measureText(s).width;if(!on(x,y,-10))return;for(const b of boxes)if(Math.hypot(b[0]-x,b[1]-y)<(b[2]+tw)*.36)return;boxes.push([x,y,tw]);g.save();g.translate(x,y);g.rotate(a);g.lineWidth=3.5*U;g.strokeStyle=halo;g.strokeText(s,0,0);g.fillStyle=col;g.fillText(s,0,0);g.restore()};
  if(big)for(const [s,x,z] of BIG)text(s,...at(x,z),k<1?15:19,0,'#17351f','#f4f1e6d8');
  for(const l of labels){if(l.k&&k<(big?.85:1.1)*U)continue;let a=l.a+(v.rot||0);a=Math.atan2(Math.sin(a),Math.cos(a));if(a>Math.PI/2)a-=Math.PI;if(a<-Math.PI/2)a+=Math.PI;text(l.t,...at(l.x,l.z),big?13:12,a,INK,'#fbfaf5e6')}
  const dot=(x,z,r,f,s)=>{const [a,b]=at(x,z);if(!on(a,b))return;g.beginPath();g.arc(a,b,r*U,0,7);g.fillStyle=f;g.fill();g.lineWidth=2*U;g.strokeStyle=s;g.stroke()};
  for(const s of W.STORIES)dot(...s.at,big?6:5,'#1d4a34','#fff');W.LANTERNS.forEach((l,i)=>found.has(i)&&dot(...l.at,big?6:4.5,'#e3a92c','#fff'));
  for(const s of spots){const [a,b]=at(s.x,s.z);if(!on(a,b)||(!big&&Math.hypot(a-w/2,b-h/2)>w*.5))continue;const L={bike:'B',scooter:'S',car:'C',kayak:'K',bus:'Bus',train:'Train'}[s.kind]??'';g.font=`600 ${(big?12:11)*U}px Public, sans-serif`;const tw=Math.max(18*U,g.measureText(L).width+10*U);g.fillStyle='#22496b';g.strokeStyle='#fff';g.lineWidth=1.5*U;g.beginPath();g.roundRect(a-tw/2,b-9*U,tw,18*U,5*U);g.fill();g.stroke();g.fillStyle='#fff';g.fillText(L,a,b+.5*U)}
  // you are here: a pulsing ring, a wide view cone and a solid arrow
  const [a,b]=at(pl.x,pl.z),q=big?1.35:1,p=(t*.8)%1;g.save();g.translate(a,b);g.beginPath();g.arc(0,0,(12+26*p)*U*q,0,7);g.strokeStyle=`rgba(209,41,31,${.75*(1-p)})`;g.lineWidth=3*U;g.stroke();g.rotate(-pl.yaw+(v.rot||0));
  const cone=g.createRadialGradient(0,0,0,0,0,52*U*q);cone.addColorStop(0,'rgba(209,41,31,.42)');cone.addColorStop(1,'rgba(209,41,31,0)');g.fillStyle=cone;g.beginPath();g.moveTo(0,0);g.arc(0,0,52*U*q,-Math.PI/2-.52,-Math.PI/2+.52);g.fill();
  const s=13*U*q;g.beginPath();g.moveTo(0,-s);g.lineTo(s*.76,s*.8);g.lineTo(0,s*.42);g.lineTo(-s*.76,s*.8);g.closePath();g.fillStyle='#d1291f';g.strokeStyle='#fff';g.lineWidth=3*U;g.stroke();g.fill();g.restore();
  if(big){g.font=`600 ${15*U}px Public, sans-serif`;const l='You are here',tw=g.measureText(l).width+18*U,y=b+34*U;g.fillStyle='#d1291f';g.beginPath();g.roundRect(a-tw/2,y-13*U,tw,26*U,6*U);g.fill();g.fillStyle='#fff';g.fillText(l,a,y+.5*U)}
  return{inv:(u,y)=>{const A=u-w/2,B=y-h/2;return[v.x+(A*cr+B*sr)/k,v.z+(-A*sr+B*cr)/k]}}}
