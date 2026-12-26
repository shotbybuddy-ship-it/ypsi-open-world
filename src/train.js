// The railroad: a passenger train that calls at the Depot, long freights that roll through, and the crossing gates.
// Trains run on the real main line. s = metres along it, west to east. sA = position of the train's east end.
import * as W from './world.js'; import {resample,smooth,posAt,dirAt,network,lineD} from './traffic.js';
export const UNIT={engine:{L:20.6,b:6.9},coach:{L:25.6,b:8.9},hood:{L:18.2,b:5.6},boxcar:{L:15.6,b:5.6},hopper:{L:16.6,b:6.5},tanker:{L:16.2,b:6.2},gondola:{L:16.4,b:5.9}};
const GAPU=.95,COL=[0x6b3a2a,0x7a4632,0x5b5f5c,0x8a7a55,0x4a5a66,0x6e6a62,0x57422f,0x3f4c44,0x8d8a82],hyp=Math.hypot;
export class Rail{
  constructor({railTop=null,seed=11}={}){this.X=network().rails.X;const p=smooth(resample(network().rails.main,2),4,2);let L=0;for(let i=1;i<p.length;i++)L+=hyp(p[i][0]-p[i-1][0],p[i][1]-p[i-1][1]);this.g={p,L,ds:L/(p.length-1)};this.R=W.rng(seed);
    const B=W.BOUNDS,inb=q=>q[0]>B.x0&&q[0]<B.x1&&q[1]>B.z0&&q[1]<B.z1;let a=p.findIndex(inb),b=p.length-1;while(!inb(p[b]))b--;this.s0=a*this.g.ds;this.s1=b*this.g.ds;
    // rail height, evened out along the line
    let h=p.map(([x,z],i)=>{for(const d of W.DECKS)if(d.k=='rail'){const q=W.deckY(d,x,z,.2);if(q!==null)return q+.14}return i<a||i>b?NaN:W.height(x,z)+(railTop?.(x,z)??.2)});for(let i=a-1;i>=0;i--)h[i]=h[a];for(let i=b+1;i<h.length;i++)h[i]=h[b];for(let k=0;k<2;k++)h=h.map((_,i)=>{let s=0,c=0;for(let j=Math.max(0,i-3);j<=Math.min(h.length-1,i+3);j++){s+=h[j];c++}return s/c});this.h=h;
    for(const x of this.X)x.s=this.nearest(x.x,x.z);const D=W.PLACES.find(q=>q[0]=='The Depot');this.depot=this.nearest(D[1],D[2])-10;
    this.units=[];this.v=0;this.dir=1;this.state='wait';this.wait=9;this.next=['P+','F+','P-','F-'];this.aboard=false;this.gates=this.X.map(()=>({k:0,t:0}));this.t=0}
  nearest(x,z){let b=0,d=1e9;this.g.p.forEach((q,i)=>{const e=hyp(q[0]-x,q[1]-z);if(e<d){d=e;b=i}});return b*this.g.ds}
  y(s){const u=Math.min(this.h.length-1.001,Math.max(0,s/this.g.ds)),i=u|0;return this.h[i]+(this.h[i+1]-this.h[i])*(u-i)}
  // put a train at one end of the line (units listed from its east end)
  make(code){const P=code[0]=='P',R=this.R,k=P?['engine','coach','coach','coach','coach','engine']:['hood','hood',...Array.from({length:15},()=>['boxcar','boxcar','hopper','hopper','tanker','gondola'][Math.floor(R()*6)])];this.dir=code[1]=='+'?1:-1;if(!P&&this.dir<0)k.reverse();let o=0;this.kind=P?'P':'F';this.units=k.map((t,i)=>{const L=UNIT[t].L,u={t,off:o+L/2,flip:P?i>0&&i==k.length-1:t=='hood'?(this.dir>0?i==1:i==k.length-1):false,col:P||t=='hood'?0xffffff:COL[Math.floor(R()*COL.length)],num:i};if(P&&t=='coach')u.flip=false;o+=L+GAPU;return u});this.len=o-GAPU;
    this.sA=this.dir>0?this.s0-4:this.s1+4+this.len;this.v=P?17:12;this.state='run';this.stop=P?this.depot+this.len/2:null;this.where='The Depot'}
  get head(){return this.dir>0?this.sA:this.sA-this.len} get active(){return this.units.length>0} get standing(){return this.active&&this.v<.05&&(this.state=='depot'||this.state=='end')}
  // seconds until a passenger train will be standing at the Depot, or null
  eta(){if(this.state=='depot')return 0;if(this.kind=='P'&&this.active&&this.stop===this.depot+this.len/2)return Math.abs(this.stop-this.sA)/13+4;return null}
  step(dt){this.t+=dt;
    if(!this.active){this.wait-=dt;if(this.wait<0){const c=this.next.shift();this.next.push(c);this.make(c)}}
    else if(this.state=='depot'||this.state=='end'){this.v=0;this.dwell-=dt;if(this.dwell<=0){if(this.state=='end')this.dir*=-1;this.leave()}}
    else{const top=this.kind=='P'?19:12.5;let lim=top;if(this.stop!==null){const d=(this.stop-this.sA)*this.dir;lim=Math.min(top,Math.sqrt(2*.95*Math.max(0,d-.02)));if(d<.12){this.v=0;const depot=Math.abs(this.sA-this.depot-this.len/2)<2;this.state=depot?'depot':'end';this.dwell=depot?42:9}}
      if(this.state=='run'){this.v+=Math.max(-1.15*dt,Math.min(.75*dt,lim-this.v));this.v=Math.min(this.v,lim+.4);const mv=Math.max(.02*dt,this.v*dt);this.sA+=this.dir*(this.stop!==null?Math.min(mv,Math.abs(this.stop-this.sA)):mv);
        if(this.dir>0?this.sA-this.len>this.s1+6:this.sA<this.s0-6){this.units=[];this.v=0;this.state='wait';this.wait=26+this.R()*20;this.stop=null}}}
    // crossings: lights for a train less than about 24 seconds away, until its tail is clear
    const lead=Math.max(this.v,this.dir&&this.state!='run'?9:0)*24+26;for(const x of this.X){let c=false;if(this.active){const h=this.head,g=(x.s-h)*this.dir,on=x.s<this.sA+7&&x.s>this.sA-this.len-7,stopsBefore=this.stop!==null&&this.state=='run'&&(this.stop-this.sA)*this.dir<g-6;c=on||(g>0&&g<lead&&!stopsBefore&&(this.state=='run'||(this.dwell<20&&this.wayAhead(x))))}x.closed=c}
    this.X.forEach((x,i)=>{const G=this.gates[i];G.t=x.closed?G.t+dt:0;const want=x.closed&&G.t>3.2?1:0;G.k+=Math.max(-dt/6,Math.min(dt/7,want-G.k))})}
  // at an end stop the train is about to go back the way it came
  wayAhead(x){const d=this.state=='end'?-this.dir:this.dir;return(x.s-(d>0?this.sA:this.sA-this.len))*d>0}
  leave(){this.state='run';const D=this.depot+this.len/2;if(this.aboard){const e=this.dir>0?this.s1-8:this.s0+this.len+8,toD=(D-this.sA)*this.dir>8;this.stop=toD?D:e;this.where=toD?'The Depot':this.dir>0?'East end of the line':'West end of the line'}else{const toD=(D-this.sA)*this.dir>8;this.stop=toD?D:null}}
  setAboard(on){this.aboard=on;if(this.state=='run'&&this.kind=='P'){if(on&&this.stop===null)this.leave();else if(!on&&this.stop!==null&&Math.abs(this.stop-this.depot-this.len/2)>2)this.stop=null}}
  // where unit u is now: middle, heading and tilt (its front looks east unless flipped)
  at(u){const s=this.sA-u.off,b=UNIT[u.t].b,f=posAt(this.g,s+b),r=posAt(this.g,s-b),yf=this.y(s+b),yr=this.y(s-b),k=u.flip?-1:1,dx=(f[0]-r[0])*k,dz=(f[1]-r[1])*k;return{x:(f[0]+r[0])/2,z:(f[1]+r[1])/2,y:(yf+yr)/2,yaw:Math.atan2(-dx,-dz),pitch:Math.atan2(yf-yr,2*b)*k,s,seen:s>this.s0-2&&s<this.s1+2}}
  // a few freight cars left standing on the quiet branch, clear of streets, houses and the main line
  parked(){const o=[],N=network().rails;for(const line of N.branch){const p=resample(line,1),g={p,L:p.length-1,ds:1};for(let s=10;s<g.L-9;s+=3){const a=posAt(g,s-8),m=posAt(g,s),b=posAt(g,s+8);if(o.length>5)return o;const ok=[a,m,b].every(q=>q[0]>W.BOUNDS.x0+9&&q[0]<W.BOUNDS.x1-9&&q[1]<W.BOUNDS.z1-9&&lineD(q[0],q[1],N.main)>4.6&&!W.roadsNear(...q).some(r=>W.lineDist(q[0],q[1],r.p)<r.w/2+7)&&!W.buildingsNear(...q).some(c=>W.lineDist(q[0],q[1],[...c.p,c.p[0]])<2.6)&&W.ground(...q)!=6)&&hyp(a[0]-b[0],a[1]-b[1])>15.6;if(!ok||o.some(q=>hyp(q.x-m[0],q.z-m[1])<17.4))continue;const t=['boxcar','gondola','hopper'][o.length%3];o.push({t,x:m[0],z:m[1],yaw:Math.atan2(a[0]-b[0],a[1]-b[1]),col:COL[(o.length*5+1)%COL.length]})}}return o}
  // two masts for every crossing, on the driver's right, clear of the rails
  masts(){const o=[];this.X.forEach((x,i)=>{for(const k of[1,-1]){const t=[x.t[0]*k,x.t[1]*k],n=[-t[1],t[0]],d0=x.w/2+.95;for(let d=4.4;d<24;d+=.4){let off=d0,px,pz;do{px=x.x-t[0]*d+n[0]*off;pz=x.z-t[1]*d+n[1]*off;off+=.3}while(off<d0+2&&[1,10].includes(W.ground(px,pz)));if(lineD(px,pz,this.g.p)>3.9){o.push({x:px,z:pz,yaw:Math.atan2(-t[0],-t[1]),i,arm:Math.min(1.35,(x.w/2+.75)/6)});break}}}});return o}
}
