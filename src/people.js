// People out and about: they walk the real sidewalks (D.walks as a graph), wait at crosswalks, stand outside shops, wait for the bus, sit on benches.
// A fixed pool of avatars follows the player round; nobody appears or vanishes in view up close. list = [{x,z,r}] for traffic to stop for.
import * as W from './world.js'; import {solve,blocked} from './collide.js'; import {Avatar,people} from './avatar.js';
const hyp=Math.hypot,PI=Math.PI,wrap=a=>Math.atan2(Math.sin(a),Math.cos(a)),D=W.D,SEE=112;
// ---------- graph: ends of walks joined to each other, and to the middle of any walk they touch ----------
function graph(){const nodes=[],grid=new Map(),K=(x,z)=>Math.round(x)+','+Math.round(z),node=(x,z)=>{for(let u=-1;u<2;u++)for(let v=-1;v<2;v++)for(const n of grid.get(K(x+u,z+v))??[])if(hyp(n.x-x,n.z-z)<.4)return n;const n={x,z,e:[]};nodes.push(n);const k=K(x,z);grid.has(k)?grid.get(k).push(n):grid.set(k,[n]);return n};
  for(const w of D.walks)for(const p of[w.p[0],w.p.at(-1)])node(...p);
  const edges=[];for(const w of D.walks){const cuts=[];for(let i=0;i<w.p.length-1;i++){const a=w.p[i],b=w.p[i+1],dx=b[0]-a[0],dz=b[1]-a[1],L=hyp(dx,dz);if(!L)continue;const seen=new Set();for(let s=0;s<=L+1;s+=1){const x=a[0]+dx*Math.min(1,s/L),z=a[1]+dz*Math.min(1,s/L);for(let u=-1;u<2;u++)for(let v=-1;v<2;v++)for(const n of grid.get(K(x+u,z+v))??[])if(!seen.has(n)){seen.add(n);const t=((n.x-a[0])*dx+(n.z-a[1])*dz)/L/L;if(t>-1e-3&&t<1.001&&hyp(a[0]+dx*t-n.x,a[1]+dz*t-n.z)<.4)cuts.push([i+Math.min(.9999,Math.max(0,t)),n])}}}
    cuts.sort((a,b)=>a[0]-b[0]);const C=cuts.filter((c,i)=>!i||c[1]!==cuts[i-1][1]);for(let i=0;i<C.length-1;i++){const[ta,A]=C[i],[tb,B]=C[i+1],p=[[A.x,A.z]];for(let k=Math.floor(ta)+1;k<=tb;k++)p.push(w.p[k]);p.push([B.x,B.z]);const d=[0];for(let k=1;k<p.length;k++)d.push(d[k-1]+hyp(p[k][0]-p[k-1][0],p[k][1]-p[k-1][1]));if(d.at(-1)<.3&&A!==B){A.e.push([null,B]);B.e.push([null,A]);continue}if(d.at(-1)<.3)continue;let inn=0;for(let q=0;q<9;q++){const m=along({p,d,L:d.at(-1)},d.at(-1)*(q+.5)/9,true);if(W.ground(m[0],m[1])==3)inn++}if(inn>2)continue;const e={p,d,L:d.at(-1),A,B,w:w.w,cross:w.t!='sidewalk'};edges.push(e);A.e.push([e,B]);B.e.push([e,A])}}
  // tiny gaps are folded away so a walker always gets a real edge
  for(const n of nodes){const o=[],q=[n],s=new Set(q);while(q.length){const a=q.pop();for(const[e,b]of a.e){if(e)o.push([e,b,e.A===a]);else if(!s.has(b)){s.add(b);q.push(b)}}}n.o=o}return{nodes,edges}}
const along=(e,s,fw)=>{s=Math.max(0,Math.min(e.L,fw?s:e.L-s));let i=1;while(i<e.d.length-1&&e.d[i]<s)i++;const a=e.p[i-1],b=e.p[i],l=e.d[i]-e.d[i-1]||1,t=(s-e.d[i-1])/l,k=fw?1:-1;return[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,(b[0]-a[0])/l*k,(b[1]-a[1])/l*k]};
export async function build(ctx){
  const {scene,atmo}=ctx,R=W.rng(4242),{edges}=graph();const mid=e=>along(e,e.L/2,true);
  // how busy each stretch is: shops, bars, campus and civic buildings near it
  const SHOP=new Set([21,23,65,61,63,11,14,92,93,94,95]);for(const e of edges){const m=mid(e);let b=.25;for(const q of W.buildingsNear(m[0],m[1]))if(SHOP.has(q.t)&&hyp(q.c[0]-m[0],q.c[1]-m[1])<45)b+=q.t==65||q.t==21?1.1:.55;e.m=m;e.busy=Math.min(5,b)*(e.cross?0:1)}
  const cell=new Map();for(const e of edges){const k=Math.floor(e.m[0]/60)+','+Math.floor(e.m[1]/60);cell.has(k)?cell.get(k).push(e):cell.set(k,[e])}
  const edgesNear=(x,z,r)=>{const o=[];for(let i=Math.floor((x-r)/60);i<=Math.floor((x+r)/60);i++)for(let j=Math.floor((z-r)/60);j<=Math.floor((z+r)/60);j++)for(const e of cell.get(i+','+j)??[])o.push(e);return o};
  // places to stand or sit. Yaw is the way they face
  const spots=[],C=ctx.mods.clutter??{};const add=(x,z,yaw,pose,p,o={})=>spots.push({x,z,yaw,pose,k:W.hash(x,z)<p,...o});
  for(const b of C.benches??[])add(b.x,b.z,b.yaw,'sit',.30);for(const s of C.busStops??[]){const f=[-Math.sin(s.yaw),-Math.cos(s.yaw)];for(let i=0;i<3;i++)if(W.hash(s.x+i,s.z)<.33)add(s.x-f[0]*.5+f[1]*(.9+i*.95),s.z-f[1]*.5-f[0]*(.9+i*.95),s.yaw+(W.hash(s.z,i)-.5)*.8,['phone','pockets',null][Math.floor(W.hash(i,s.x)*3)],1)}
  for(const e of edges){if(e.busy<1.5||e.L<6)continue;for(let s=3;s<e.L-2;s+=11){if(R()>.17*Math.min(2.2,e.busy))continue;const[x,z,tx,tz]=along(e,s+R()*4,true);
      for(const k of R()<.5?[1,-1]:[-1,1]){let d=.8;while(d<6&&W.ground(x-tz*k*d,z+tx*k*d)!=W.C.BUILDING)d+=.2;if(d>=6)continue;const X=x-tz*k*(d-.75),Z=z+tx*k*(d-.75);if(blocked(X,Z,.3)||W.ground(X,Z)==W.C.ROAD)break;const out=Math.atan2(-(tz*k),tx*k);
        if(R()<.38){const a=Math.atan2(-tx,-tz);add(X-tx*.48,Z-tz*.48,a+(R()-.5)*.4,'talk',1,{pair:1});add(X+tx*.48,Z+tz*.48,a+PI+(R()-.5)*.4,R()<.6?'talk':'pockets',1,{pair:1})}else add(X,Z,out+(R()-.5)*1.3,['phone','phone','pockets',null][Math.floor(R()*4)],1);break}}}
  // ---------- the pool ----------
  const MAX=34,names=(await people().catch(()=>[])).filter(n=>n!='p0'),P=[],list=[];if(!names.length)return{list,update(){}};
  const pool=await Promise.all(Array.from({length:MAX},(_,i)=>Avatar.create({seed:i*7.3+1,who:names[i%names.length]})));for(const a of pool){a.root.visible=false;scene.add(a.root);P.push({a,on:false,x:0,z:0,y:0,yaw:0,v:0,want:1.2,r:.34,acc:0,id:P.length})}
  let cap=26,shadow=true,clock=0,tick=0;const crowd=()=>{const h=atmo.hour,d=h>7&&h<20?1:h>=20&&h<23?.6:h>=6&&h<=7?.5:.2;return Math.round(cap*d*(atmo.rain>.2?.55:1)*(atmo.season=='winter'?.8:1))};
  const cam=ctx.cam,seen=(x,z,d)=>{if(d<16)return true;if(d>SEE*.8)return false;const e=cam.matrixWorld.elements;return -(e[8]*(x-cam.position.x)+e[10]*(z-cam.position.z))>d*.35};
  const free=(x,z,r=1.1)=>!P.some(q=>q.on&&hyp(q.x-x,q.z-z)<r);
  function walker(p,f,first){const E=edgesNear(f.x,f.z,SEE);let t=0;for(const e of E)t+=e.busy*Math.min(e.L,40);for(let n=0;n<14;n++){let q=R()*t,e=null;for(const c of E)if((q-=c.busy*Math.min(c.L,40))<=0){e=c;break}if(!e)return false;const s=R()*e.L,fw=R()<.5,[x,z,tx,tz]=along(e,s,fw),d=hyp(x-f.x,z-f.z);if(d>SEE||d<(first?5:24)||(!first&&seen(x,z,d)&&d<75)||!free(x,z))continue;
      Object.assign(p,{on:true,mode:'walk',e,s,fw,spot:null,off:Math.min(.75,Math.max(0,(e.w??1.6)/2-.4))*(.35+R()*.65),want:1.02+R()*.48,v:1,wait:0,stuck:0,pose:R()<.16?'pockets':R()<.10?'phone':null});p.x=x-tz*p.off;p.z=z+tx*p.off;p.yaw=Math.atan2(-tx,-tz);p.y=W.floorAt(p.x,p.z);return true}return false}
  function stand(p,s){Object.assign(p,{on:true,mode:'stand',spot:s,x:s.x,z:s.z,yaw:s.yaw,v:0,pose:s.pose});p.y=W.floorAt(s.x,s.z);s.by=p}
  const off=p=>{p.on=false;p.a.root.visible=false;if(p.spot)p.spot.by=null;p.spot=null};
  // is it safe to step off the kerb onto crossing e?
  function mayCross(p,e,fw){const[x,z,tx,tz]=along(e,0,fw);let best=1e9,si=-1;D.signals.forEach((s,i)=>{const d=hyp(s[0]-x,s[1]-z);if(d<best){best=d;si=i}});if(best<26&&C.signalState){const s=C.signalState(si);if(s)return(Math.abs(tz)>Math.abs(tx)?s.ns:s.ew)=='g'}
    if(p.wait>9)return true;if(p.wait<.7)return false;const m=e.m,V=ctx.mods.vehicles?.list??[];for(const c of V){const d=hyp(c.x-m[0],c.z-m[1]);if(d<17&&d>e.L*.5+3){const o=c._px===undefined?0:hyp(c.x-c._px,c.z-c._pz);if(o>.02)return false}}return true}
  function next(p){const n=p.fw?p.e.B:p.e.A,[,,tx,tz]=along(p.e,p.e.L,p.fw);let t=0;const o=n.o.filter(q=>q[0]!==p.e).map(q=>{const[,,ux,uz]=along(q[0],Math.min(.5,q[0].L),q[2]),c=ux*tx+uz*tz,w=(c>.7?5:c>-.3?1.6:.12)*(.5+Math.min(3,q[0].busy||1.2)*.5)*(q[0].L<1.5&&q[1].o.length<2?.05:1);t+=w;return[q,w]});if(!o.length||t<.05)return[p.e,!p.fw];let r=R()*t;for(const[q,w]of o)if((r-=w)<=0)return[q[0],q[2]];return[o[0][0][0],o[0][0][2]]}
  function walk(p,dt){let e=p.e,want=p.want;
    if(p.s>=p.e.L-.5){p.nx??=next(p);const[ne,nf]=p.nx;if(ne.cross&&!p.e.cross&&!mayCross(p,ne,nf)){p.wait+=dt;p.v+=(0-p.v)*Math.min(1,dt*5);return}p.wait=0;p.nx=null;p.e=ne;p.fw=nf;p.s=.05;p.off=Math.min(p.off||.4,Math.max(.1,(ne.w??1.6)/2-.35));e=ne}
    if(e.cross)want*=1.18;let[x,z,tx,tz]=along(e,Math.min(e.L,p.s+1.1),p.fw),side=p.off;
    // step round people, slow down behind them
    let push=0;const fx=-Math.sin(p.yaw),fz=-Math.cos(p.yaw),pl=ctx.pl;const dodge=(qx,qz,r)=>{const dx=qx-p.x,dz=qz-p.z,d=hyp(dx,dz);if(d>2.6||d<.01)return;const f=dx*fx+dz*fz;if(f<.1)return;const s=-dx*fz+dz*fx;if(Math.abs(s)<r){push+=(s>=0?-1:1)*(1-d/2.6)*.9;if(d<.95)want=Math.min(want,.25)}};
    for(const q of P)if(q.on&&q!==p)dodge(q.x,q.z,.6);if(!pl.vehicle&&!pl.drone)dodge(pl.x,pl.z,.75);
    x+=-tz*(side+push);z+=tx*(side+push);const yaw=Math.atan2(-(x-p.x),-(z-p.z));p.yaw+=wrap(yaw-p.yaw)*Math.min(1,dt*3.6);p.v+=(want*Math.max(.35,Math.cos(wrap(yaw-p.yaw)))-p.v)*Math.min(1,dt*3);
    const X=p.x-Math.sin(p.yaw)*p.v*dt,Z=p.z-Math.cos(p.yaw)*p.v*dt;let[a,b]=solve(X,Z,.24,p.y);const moved=hyp(a-p.x,b-p.z);p.x=a;p.z=b;
    // progress along the edge is measured, not assumed, so a detour round a pole does not skip ahead
    const[cx,cz,ux,uz]=along(e,p.s,p.fw);p.s+=Math.max(0,Math.min(p.v*dt*1.6,(p.x-cx)*ux+(p.z-cz)*uz));if(moved<p.want*dt*.3&&want>.5){p.stuck+=dt;if(p.stuck>1.6){p.stuck=0;if(R()<.5){p.off=-p.off}else{p.fw=!p.fw;p.s=e.L-p.s;p.nx=null}}}else p.stuck=Math.max(0,p.stuck-dt)}
  function assign(f,first){const n=crowd(),still=Math.round(n*.36);for(const p of P)if(p.on){const d=hyp(p.x-f.x,p.z-f.z);if(d>SEE+14)off(p)}
    let on=P.filter(p=>p.on),st=on.filter(p=>p.mode=='stand').length;for(const p of on.slice().reverse())if(on.length>n&&!seen(p.x,p.z,hyp(p.x-f.x,p.z-f.z))){off(p);on=on.filter(q=>q!==p)}
    const idle=P.filter(p=>!p.on);let room=Math.min(idle.length,n-on.length);if(room<=0)return;
    if(st<still){const near=spots.filter(s=>s.k&&!s.by).map(s=>[hyp(s.x-f.x,s.z-f.z),s]).filter(([d,s])=>d<SEE&&(first?d>3:!seen(s.x,s.z,d)||d>78)).sort((a,b)=>a[0]-b[0]);for(const[,s]of near){if(st>=still||room<=0||(s.pose=='sit'&&atmo.rain>.2))break;if(!free(s.x,s.z,.7))continue;stand(idle.shift(),s);st++;room--}}
    while(room-->0&&idle.length)if(!walker(idle.shift(),f,first))break}
  let started=false;
  const api={list,spots,pool:P,edges,
    update(dt,now,focus){clock+=dt;tick++;if(!started||hyp(focus.x-api.fx,focus.z-api.fz)>90){for(const p of P)if(p.on)off(p);assign(focus,true);started=true;clock=0}else if(clock>.7){clock=0;assign(focus,false)}api.fx=focus.x;api.fz=focus.z;
      list.length=0;const cx=cam.position.x,cz=cam.position.z,pl=ctx.pl;for(const p of P){if(!p.on)continue;if(p.mode=='walk')walk(p,dt);list.push(p);
        const d=hyp(p.x-cx,p.z-cz),a=p.a;if(!a.lod(d,shadow))continue;p.acc+=dt;const every=d<28?1:d<60?2:3;if((tick+p.id)%every)continue;const g=W.floorAt(p.x,p.z,p.y+.5);p.y+=(g-p.y)*Math.min(1,p.acc*12);
        // people nearby may look up at you for a moment
        const dx=pl.x-p.x,dz=pl.z-p.z,q=hyp(dx,dz),rel=wrap(Math.atan2(-dx,-dz)-p.yaw);a.gl.look=q<3.6&&Math.abs(rel)<1.15&&Math.sin(now*.45+p.id*2.4)>.1?[rel,-.02]:null;
        a.pose(p.pose);a.update(p.acc,p.x,p.y,p.z,p.yaw,p.v);p.acc=0}
      for(const c of ctx.mods.vehicles?.list??[]){c._px=c.x;c._pz=c.z}},
    setQuality(q){cap=[14,24,34][q];shadow=q>0}};
  return api}
