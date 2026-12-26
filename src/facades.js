// Building parts. `Out` collects triangles per material in a local wall frame (u right, v up, w out of the wall, metres);
// the other exports draw windows, doors, shop fronts, cornices, porches, wall clutter and roofs with it.
// Out.far = cheap distant version. Out.det = true sends small parts to a separate batch that only shows close up.
import * as THREE from 'three'; import {M,decalUV} from './materials.js';
export const TILE={brick:2,brickpaint:2,stone:2.4,asphalt:5,concrete:3,paver:1.6,shingle:2,siding:1,wood:1.2,gravel:2.5,grass:4,stucco:3,block:2.4,metalroof:1,rust:1,dirt:3,membrane:4,glassbrick:1,chainlink:1};
const s2l=v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4; export const lin=h=>[s2l((h>>16)/255),s2l((h>>8&255)/255),s2l((h&255)/255)];
export const mul=(c,k)=>[c[0]*k,c[1]*k,c[2]*k], mix=(a,b,t)=>[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,a[2]+(b[2]-a[2])*t];
export const F_=1,B_=2,L_=4,R_=8,T_=16,D_=32; // box faces to skip
const ST=11;
class Buf{constructor(){this.d=new Float32Array(ST*512);this.i=new Uint32Array(1536);this.n=0;this.k=0}
  room(v,x){if((this.n+v)*ST>this.d.length){const o=this.d;this.d=new Float32Array(Math.max(o.length*2,(this.n+v)*ST));this.d.set(o)}if(this.k+x>this.i.length){const o=this.i;this.i=new Uint32Array(Math.max(o.length*2,this.k+x));this.i.set(o)}}}
export class Out{
  constructor(far=false){this.far=far;this.det=false;this.B=new Map();this.S=[];this.ou=0;this.g=0;this.top=1e9;this.F=[0,0,0,1,0]}
  at(x,y,z,ux,uz){this.F=[x,y,z,ux,uz];this.S.length=0;return this}
  // move to a local point and turn: 0 same wall, PI/2 the wall round the right corner, PI the back, -PI/2 the left
  push(u,v,w,ang=0){const [x,y,z,a,c]=this.F,k=Math.cos(ang),s=Math.sin(ang);this.S.push(this.F);this.F=[x+u*a-w*c,y+v,z+u*c+w*a,k*a+s*c,k*c-s*a];return this}
  pop(){this.F=this.S.pop()}
  world(u,v,w){const F=this.F;return[F[0]+u*F[3]-w*F[4],F[1]+v,F[2]+u*F[4]+w*F[3]]}
  buf(m){const k=this.det&&!this.far?m+'~':m;let b=this.B.get(k);b||this.B.set(k,b=new Buf());return b}
  v(b,u,v,w,a,e,c,s,t,r,g,l){const F=this.F,D=b.d,o=b.n++*ST;D[o]=F[0]+u*F[3]-w*F[4];D[o+1]=F[1]+v;D[o+2]=F[2]+u*F[4]+w*F[3];D[o+3]=a*F[3]-c*F[4];D[o+4]=e;D[o+5]=a*F[4]+c*F[3];D[o+6]=s;D[o+7]=t;D[o+8]=r;D[o+9]=g;D[o+10]=l}
  q(b){const n=b.n-4,I=b.i;let k=b.k;I[k++]=n;I[k++]=n+1;I[k++]=n+2;I[k++]=n;I[k++]=n+2;I[k++]=n+3;b.k=k}
  // flat rectangle facing out. k0,k1: brightness at the bottom and top edge
  rect(m,u0,v0,u1,v1,w,c,k0=1,k1=1){if(u1-u0<1e-3||v1-v0<1e-3)return;const b=this.buf(m),T=TILE[m]??1,o=this.ou,[r,g,l]=c;b.room(4,6);
    this.v(b,u0,v0,w,0,0,1,(u0+o)/T,v0/T,r*k0,g*k0**1.06,l*k0**1.16);this.v(b,u1,v0,w,0,0,1,(u1+o)/T,v0/T,r*k0,g*k0**1.06,l*k0**1.16);this.v(b,u1,v1,w,0,0,1,(u1+o)/T,v1/T,r*k1,g*k1**1.06,l*k1**1.16);this.v(b,u0,v1,w,0,0,1,(u0+o)/T,v1/T,r*k1,g*k1**1.06,l*k1**1.16);this.q(b)}
  // any flat convex shape, points [u,v,w] anticlockwise seen from its front
  poly(m,P,c,k=null){let a=0,e=0,f=0;const n=P.length;for(let i=0;i<n;i++){const p=P[i],q=P[(i+1)%n];a+=(p[1]-q[1])*(p[2]+q[2]);e+=(p[2]-q[2])*(p[0]+q[0]);f+=(p[0]-q[0])*(p[1]+q[1])}const l=Math.hypot(a,e,f);if(l<1e-6)return;a/=l;e/=l;f/=l;
    let tx=f,tz=-a,h=Math.hypot(tx,tz);if(h<.03){tx=1;tz=0}else{tx/=h;tz/=h}const bx=e*tz,by=f*tx-a*tz,bz=-e*tx,b=this.buf(m),T=TILE[m]??1,o=this.ou;b.room(n,(n-2)*3);const s=b.n;
    for(let i=0;i<n;i++){const p=P[i],j=k?k[i]:1;this.v(b,p[0],p[1],p[2],a,e,f,(p[0]*tx+p[2]*tz+o)/T,(p[0]*bx+p[1]*by+p[2]*bz)/T,c[0]*j,c[1]*j**1.06,c[2]*j**1.16)}for(let i=1;i<n-1;i++){b.i[b.k++]=s;b.i[b.k++]=s+i;b.i[b.k++]=s+i+1}}
  tri2(m,P,I,y,c,up=1){const b=this.buf(m),T=TILE[m]??1;b.room(P.length,I.length);const s=b.n;for(const p of P)this.v(b,p[0],y,p[1],0,up,0,p[0]/T,-p[1]/T,...c);for(const i of I)b.i[b.k++]=s+i} // roof plane from a triangulated outline
  box(m,u0,v0,w0,u1,v1,w1,c,skip=B_){if(u1<=u0||v1<=v0)return;const b=this.buf(m),T=TILE[m]??1,[r,g,l]=c,V=(u,v,w,a,e,f,s,t)=>this.v(b,u,v,w,a,e,f,s/T,t/T,r,g,l);b.room(24,36);
    if(!(skip&1)){V(u0,v0,w1,0,0,1,u0,v0);V(u1,v0,w1,0,0,1,u1,v0);V(u1,v1,w1,0,0,1,u1,v1);V(u0,v1,w1,0,0,1,u0,v1);this.q(b)}
    if(!(skip&2)){V(u1,v0,w0,0,0,-1,-u1,v0);V(u0,v0,w0,0,0,-1,-u0,v0);V(u0,v1,w0,0,0,-1,-u0,v1);V(u1,v1,w0,0,0,-1,-u1,v1);this.q(b)}
    if(!(skip&4)){V(u0,v0,w0,-1,0,0,w0,v0);V(u0,v0,w1,-1,0,0,w1,v0);V(u0,v1,w1,-1,0,0,w1,v1);V(u0,v1,w0,-1,0,0,w0,v1);this.q(b)}
    if(!(skip&8)){V(u1,v0,w1,1,0,0,-w1,v0);V(u1,v0,w0,1,0,0,-w0,v0);V(u1,v1,w0,1,0,0,-w0,v1);V(u1,v1,w1,1,0,0,-w1,v1);this.q(b)}
    if(!(skip&16)){V(u0,v1,w1,0,1,0,u0,-w1);V(u1,v1,w1,0,1,0,u1,-w1);V(u1,v1,w0,0,1,0,u1,-w0);V(u0,v1,w0,0,1,0,u0,-w0);this.q(b)}
    if(!(skip&32)){V(u0,v0,w0,0,-1,0,u0,w0);V(u1,v0,w0,0,-1,0,u1,w0);V(u1,v0,w1,0,-1,0,u1,w1);V(u0,v0,w1,0,-1,0,u0,w1);this.q(b)}}
  // a board lying on the wall: its face always, its edges only close up
  board(m,u0,v0,u1,v1,w,c,w0=0){this.rect(m,u0,v0,u1,v1,w,c);if(!this.far){const d=this.det;this.det=true;this.box(m,u0,v0,w0,u1,v1,w,c,F_|B_);this.det=d}}
  // round bar between two points
  bar(m,p,q,r,c,n=6){let d=[q[0]-p[0],q[1]-p[1],q[2]-p[2]],l=Math.hypot(...d);if(l<1e-4)return;d=d.map(x=>x/l);const e=Math.abs(d[1])>.9?[1,0,0]:[0,1,0];let a=[e[1]*d[2]-e[2]*d[1],e[2]*d[0]-e[0]*d[2],e[0]*d[1]-e[1]*d[0]];l=Math.hypot(...a);a=a.map(x=>x/l);const b2=[d[1]*a[2]-d[2]*a[1],d[2]*a[0]-d[0]*a[2],d[0]*a[1]-d[1]*a[0]],b=this.buf(m),s=b.n;b.room(n*2,n*6);
    for(let i=0;i<n;i++){const t=i/n*6.2832,x=Math.cos(t),y=Math.sin(t),N=[0,1,2].map(j=>a[j]*x+b2[j]*y);this.v(b,p[0]+N[0]*r,p[1]+N[1]*r,p[2]+N[2]*r,...N,i/n,0,...c);this.v(b,q[0]+N[0]*r,q[1]+N[1]*r,q[2]+N[2]*r,...N,i/n,1,...c)}
    for(let i=0;i<n;i++){const j=(i+1)%n;for(const k of [0,1,1,0,2,2].map((k,x)=>[s+2*i,s+2*j,s+2*j+1,s+2*i,s+2*j+1,s+2*i+1][x]))b.i[b.k++]=k}}
  // picture from the sign sheet
  pic(uv,u0,v0,u1,v1,w,k=1,m='signtex'){if(!uv)return;const b=this.buf(m);b.room(4,6);this.v(b,u0,v0,w,0,0,1,uv[0],uv[1],k,k,k);this.v(b,u1,v0,w,0,0,1,uv[2],uv[1],k,k,k);this.v(b,u1,v1,w,0,0,1,uv[2],uv[3],k,k,k);this.v(b,u0,v1,w,0,0,1,uv[0],uv[3],k,k,k);this.q(b)}
  // worn spot from the shared decal sheet (only near)
  spot(n,u0,v0,u1,v1,w=.006,c=1){if(this.far)return;const d=this.det;this.det=true;this.pic(decalUV(n),u0,v0,u1,v1,w,c,'decal');this.det=d}
  d(f){if(this.far)return;const d=this.det;this.det=true;f();this.det=d}
  // finished meshes: [{key, geometry}]
  finish(){const L=[];for(const [k,b] of this.B){if(!b.k)continue;const g=new THREE.BufferGeometry(),I=new THREE.InterleavedBuffer(b.d.slice(0,b.n*ST),ST);g.setAttribute('position',new THREE.InterleavedBufferAttribute(I,3,0));g.setAttribute('normal',new THREE.InterleavedBufferAttribute(I,3,3));g.setAttribute('uv',new THREE.InterleavedBufferAttribute(I,2,6));g.setAttribute('color',new THREE.InterleavedBufferAttribute(I,3,8));g.setIndex(new THREE.BufferAttribute(b.n<65536?new Uint16Array(b.i.subarray(0,b.k)):b.i.slice(0,b.k),1));L.push({key:k,geo:g,tris:b.k/3})}return L}
}
const DARK=[.05,.05,.055],STEEL=[.42,.42,.41],GALV=[.46,.47,.47];
export const GL=(q,lit=.35,shop=0)=>[q(),lit,shop];
export const arc=(a,b,d,r,n=8)=>{if(r<=.001)return[[a,d],[b,d]];const w=(b-a)/2,R=(w*w+r*r)/(2*r),x=(a+b)/2,y=d+r-R;let t=Math.asin(Math.min(1,w/R));if(r>w)t=Math.PI-t;return Array.from({length:n+1},(_,i)=>[x+R*Math.sin(-t+2*t*i/n),y+R*Math.cos(-t+2*t*i/n)])};
// ---------- walls ----------
// brightness by height: dirt splashed up from the ground, shade under the eave
const shade=(o,v)=>{const h=v-o.g;let k=h<.9?.78+.22*Math.pow(Math.max(0,h)/.9,.55):1;const t=o.top-v;if(t<.7)k*=.78+.22*Math.max(0,t)/.7;return k};
export function strip(o,m,c,u0,u1,v0,v1,kb=1,kt=1){const cut=[v0];for(const y of [o.g+.02,o.g+.28,o.g+.9,o.top-.7])if(y>v0+.03&&y<v1-.03)cut.push(y);cut.push(v1);if(o.far){o.rect(m,u0,v0,u1,v1,0,c,shade(o,Math.max(v0,o.g+.4)),shade(o,v1-.2));return}for(let i=0;i<cut.length-1;i++)o.rect(m,u0,cut[i],u1,cut[i+1],0,c,shade(o,cut[i])*(i?1:kb),shade(o,cut[i+1])*(i==cut.length-2?kt:1))}
export function wall(o,m,c,u0,u1,v0,v1,ops=[]){if(o.far||!ops.length){strip(o,m,c,u0,u1,v0,v1);return}let x=u0;for(const p of [...ops].sort((a,b)=>a.a-b.a)){if(p.a>x)strip(o,m,c,x,p.a,v0,v1);if(p.c>v0)strip(o,m,c,p.a,p.b,v0,p.c,1,.74);const A=arc(p.a,p.b,p.d,p.r??0);
    if(p.r>.01)for(let i=0;i<A.length-1;i++){const [a,b]=A[i],[e,f]=A[i+1];o.poly(m,[[a,b,0],[e,f,0],[e,v1,0],[a,v1,0]],c,[1,1,shade(o,v1),shade(o,v1)])}else strip(o,m,c,p.a,p.b,p.d,v1);x=p.b}if(x<u1)strip(o,m,c,x,u1,v0,v1)}
// ---------- windows ----------
// p: opening {a,b,c,d,r}; S: {m,c wall, rev depth, trim, sash colour, rows:[top cols,top rows,bottom cols,bottom rows], hood, hc, sill, sm, lit, shop, kind, ac, cas casing width}
export function window(o,p,S,q){const {a,b,c,d}=p,r=p.r??0,w=b-a,g=GL(q,S.lit??.3,S.shop??0),T=S.sash??S.trim;
  if(o.far){const e=S.cas??.05;o.rect('trim',a-e,c-.12,b+e,d+r*.8+(S.hood?.22:e),.10,S.trim,.9,.95);o.rect('glass',a+.05,c+.05,b-.05,d+r*.75-.04,.2,g);return}
  const rv=S.rev??.12,A=arc(a,b,d,r),x=rv<.04?0:1,wm=S.m,wc=S.c;
  if(x){o.poly(wm,[[a,c,0],[a,c,-rv],[a,d,-rv],[a,d,0]],wc,[.7,.55,.5,.7]);o.poly(wm,[[b,c,-rv],[b,c,0],[b,d,0],[b,d,-rv]],wc,[.55,.7,.7,.5]);for(let i=0;i<A.length-1;i++){const [s,t]=A[i],[e,f]=A[i+1];o.poly(wm,[[s,t,-rv],[e,f,-rv],[e,f,0],[s,t,0]],wc,[.4,.4,.6,.6])}}
  o.poly('glass',[[a,c,-rv],[b,c,-rv],...A.slice().reverse().map(([s,t])=>[s,t,-rv])],g);
  const f=S.fr??.055,z=-rv+.045,K=[1,1],m=c+(d+r*.6-c)*(S.mid??.5);
  o.rect('trim',a,c,a+f,d,z,T,.8,.95);o.rect('trim',b-f,c,b,d,z,T,.8,.95);o.rect('trim',a+f,c,b-f,c+f*1.35,z,T,.7,.8);
  if(r>.01)for(let i=0;i<A.length-1;i++){const [s,t]=A[i],[e,h]=A[i+1],X=(a+b)/2,k=1-2*f/w,I=u=>X+(u-X)*k;o.poly('trim',[[I(s),t-f,z],[I(e),h-f,z],[e,h,z],[s,t,z]],T)}else o.rect('trim',a+f,d-f,b-f,d,z,T,.7,.7);
  const kind=S.kind??'dh',R=S.rows;
  if(kind=='dh')o.rect('trim',a+f,m-.026,b-f,m+.026,z+.012,T,.85,.95);else if(kind=='slide'||kind=='pic')o.rect('trim',(a+b)/2-.022,c+f,(a+b)/2+.022,d-f,z+.008,T);else if(kind=='tri'){const e=w*.24;o.rect('trim',a+e-.03,c+f,a+e+.03,d-f,z+.01,T);o.rect('trim',b-e-.03,c+f,b-e+.03,d-f,z+.01,T)}
  o.d(()=>{o.box('trim',a+f-.002,c+f,-rv+.004,a+f,d,z,T,F_|B_|L_|T_|D_);o.box('trim',b-f,c+f,-rv+.004,b-f+.002,d,z,T,F_|B_|R_|T_|D_);
    if(kind=='dh'){o.box('trim',a+f,m-.03,-rv+.002,b-f,m+.026,z+.012,T,F_|B_|L_|R_);if(R){const M_=(c0,c1,y0,y1)=>{for(let i=1;i<c0;i++){const u=a+f+(w-2*f)*i/c0;o.box('trim',u-.011,y0,-rv+.003,u+.011,y1,z-.006,T,B_|T_|D_)}for(let i=1;i<c1;i++){const y=y0+(y1-y0)*i/c1;o.box('trim',a+f,y-.011,-rv+.003,b-f,y+.011,z-.006,T,B_|L_|R_)}};M_(R[0],R[1],m+.02,d+r*.85-f);M_(R[2],R[3],c+f,m-.02)}}
    if(kind=='grid'&&R){for(let i=1;i<R[0];i++){const u=a+w*i/R[0];o.box('trim',u-.014,c+f,-rv+.003,u+.014,d-f+r*.8,z,T,B_|T_|D_)}for(let i=1;i<R[1];i++){const y=c+(d-c)*i/R[1];o.box('trim',a+f,y-.014,-rv+.003,b-f,y+.014,z,T,B_|L_|R_)}}
    if(S.ac)acUnit(o,(a+b)/2,c+f*1.2,-rv+.02,Math.min(.62,w-.16),q)});
  // sill and head
  const H=S.hc??S.trim,sm=S.sm??'trim',e=S.cas;
  if(S.sill!==0){const s=S.sill??.11;o.box(sm,a-.06,c-s,Math.min(0,-rv+.03),b+.06,c,rv<0?.085:.055,sm=='trim'?H:mul(H,2),B_)}
  if(e){o.board('trim',a-e,c-.02,a,d+r,.024,S.trim);o.board('trim',b,c-.02,b+e,d+r,.024,S.trim);o.board('trim',a-e,d,b+e,d+e*1.15,.028,S.trim);if(S.cap)o.box('trim',a-e-.05,d+e*1.15,0,b+e+.05,d+e*1.15+.045,.085,S.trim,B_)}
  if(S.drop&&r<.01)o.rect('trim',a+f,d-(d-c)*.3,b-f,d-f,z+.016,S.drop,.8,.9);
  if(S.shut)for(const s of [a-(e??0)-.40,b+(e??0)+.02]){o.board('trim',s,c-.03,s+.38,d+.03,.045,S.shut);o.d(()=>{const k=Math.round((d-c)/.075);for(let i=1;i<k;i++)o.box('trim',s+.05,c+i*.075,.045,s+.33,c+i*.075+.03,.055,mul(S.shut,.8),B_|L_|R_)})}
  if(S.metal){const y=d+.12,k=Math.max(3,Math.round((w+.4)/.16)),D=.62;for(let i=0;i<k;i++){const x0=a-.2+(w+.4)*i/k,x1=a-.2+(w+.4)*(i+1)/k,c2=i%3?S.metal:mul(S.metal2??S.metal,1);o.poly('trim',[[x0,y-.42,D],[x1,y-.42,D],[x1,y,.02],[x0,y,.02]],c2,[.85,.85,1,1]);o.poly('trim',[[x1,y-.43,D],[x0,y-.43,D],[x0,y-.01,.02],[x1,y-.01,.02]],mul(c2,.5));o.poly('trim',[[x0,y-.52,D],[x1,y-.52,D],[x1,y-.42,D],[x0,y-.42,D]],c2)}for(const x of [a-.2,b+.2]){const P=[[x,y-.42,D],[x,y,.02],[x,y-.42,.02]];o.poly('trim',x<a?[P[2],P[0],P[1]]:[P[0],P[2],P[1]],mul(S.metal,.8))}}
  if(S.bars)o.d(()=>{const n=Math.round(w/.13);for(let i=0;i<=n;i++){const x=a+w*i/n;o.box('metal',x-.008,c-.02,.03,x+.008,d+r*.6,.046,DARK,B_)}for(const y of [c+.05,(c+d)/2,d-.05])o.box('metal',a-.05,y,.026,b+.05,y+.03,.034,DARK,B_)});
  if(S.sill!==0&&!e&&q()<.5)o.spot(q()<.75?'waterrun':'rustrun',a-.05,c-.95-.5*q(),b+.05,c-.08,.007,.9);
  head(o,p,S,H)}
export function head(o,p,S,H){const {a,b,d}=p,r=p.r??0,A=arc(a,b,d,r),w=b-a,X=(a+b)/2;
  if(S.hood=='flat')o.box(S.hm??'trim',a-.12,d+r,-.02,b+.12,d+r+.23,.03,S.hm&&S.hm!='trim'?mul(H,2):H,B_);
  else if(S.hood=='cap'){o.box('trim',a-.10,d+r,0,b+.10,d+r+.20,.05,H,B_);o.box('trim',a-.17,d+r+.20,0,b+.17,d+r+.28,.13,H,B_);for(const x of [a-.10,b+.0])o.box('trim',x,d+r-.22,0,x+.10,d+r+.2,.07,H,B_|T_)}
  else if(S.hood=='arch'||S.hood=='segh'){const t=S.hood=='arch'?.17:.2,pr=.09,drop=.26,N=A.length,O=A.map(([s,y],i)=>[X+(s-X)*(1+2*t/w),d+(y-d)*(1+t/Math.max(r,.3))+t*(S.hood=='arch'?.35:.8)]),I=[[A[0][0],d-drop],...A,[A[N-1][0],d-drop]],E=[[O[0][0],d-drop],...O,[O[N-1][0],d-drop]];
    for(let i=0;i<I.length-1;i++){const p0=I[i],p1=I[i+1],e0=E[i],e1=E[i+1];o.poly('trim',[[p0[0],p0[1],pr],[p1[0],p1[1],pr],[e1[0],e1[1],pr],[e0[0],e0[1],pr]],H);o.poly('trim',[[e0[0],e0[1],pr],[e1[0],e1[1],pr],[e1[0],e1[1],0],[e0[0],e0[1],0]],H);o.poly('trim',[[p1[0],p1[1],pr],[p0[0],p0[1],pr],[p0[0],p0[1],0],[p1[0],p1[1],0]],mul(H,.6))}
    o.box('trim',X-.09,d+r-.03,0,X+.09,d+r+t+.12,pr+.05,H,B_);for(const [s] of [E[0],E[E.length-1]])o.box('trim',s-(s<X?0:.13),d-drop-.12,0,s+(s<X?.13:0),d-drop,pr+.03,H,B_)}
  else if(S.hood=='brick'){const t=.24,O=A.map(([s,y])=>[X+(s-X)*(1+2*(r>.05?t*.6:0)/w),y+t]);for(let i=0;i<A.length-1;i++)o.poly(S.m,[[A[i][0],A[i][1],.018],[A[i+1][0],A[i+1][1],.018],[O[i+1][0],O[i+1][1],.018],[O[i][0],O[i][1],.018]],mul(S.c,.82))}
  else if(S.hood=='steel')o.rect('rust',a-.12,d+r,b+.12,d+r+.10,.006,[.5,.42,.38])}
export const acUnit=(o,x,y,w,l,q)=>{const c=mul([.62,.60,.54],.75+.35*q());o.box('trim',x-l/2,y,w,x+l/2,y+.38,w+.44,c,B_);for(let i=0;i<7;i++)o.box('black',x-l/2+.04,y+.05+i*.043,w+.44,x+l/2-.04,y+.07+i*.043,w+.445,DARK,B_|L_|R_|T_|D_);o.bar('metal',[x,y,w+.40],[x,y-.35,.0],.012,STEEL,4);if(q()<.6)o.spot('rustrun',x-.2,y-1.3,x+.2,y-.1,.008,.9)};
// ---------- doors ----------
// kinds: panel, half (glass top), storm, steel, glass (shop), roll (overhead door)
export function door(o,a,b,v0,v1,D,q){const c=D.c,T=D.trim,rv=D.rev??.1,z=-rv+.03;if(o.far){o.rect(D.kind=='glass'?'glass':'door',a,v0,b,v1,.16,D.kind=='glass'?GL(q,.6,1):c);return}
  if(D.cas!==0){const e=D.cas??.11;o.board('trim',a-e,v0,a,v1,.026,T);o.board('trim',b,v0,b+e,v1,.026,T);o.board('trim',a-e,v1,b+e,v1+e*1.2,.03,T)}
  o.poly('trim',[[a,v0,0],[a,v0,-rv],[a,v1,-rv],[a,v1,0]],mul(T,.7));o.poly('trim',[[b,v0,-rv],[b,v0,0],[b,v1,0],[b,v1,-rv]],mul(T,.7));o.poly('trim',[[a,v1,-rv],[b,v1,-rv],[b,v1,0],[a,v1,0]],mul(T,.5));o.box('concrete',a,v0-.05,-rv,b,v0+.02,.03,[.8,.8,.8],B_);
  const w=b-a,K=D.kind??'panel';
  if(K=='glass'){o.rect('glass',a,v0+.1,b,v1,-rv,GL(q,.7,1));for(const [x0,y0,x1,y1] of [[a,v0,a+.07,v1],[b-.07,v0,b,v1],[a,v0,b,v0+.22],[a,v1-.08,b,v1]])o.rect('metal',x0,y0,x1,y1,z,c);o.d(()=>{o.bar('metal',[b-.17,v0+.95,z+.05],[b-.17,v0+1.25,z+.05],.013,STEEL);{const h=.15,m=(a+b)/2;o.pic(D.pic,m-h*1.4,v0+1.5,m+h*1.4,v0+1.5+h,-rv+.01)}});return}
  if(K=='roll'){const n=Math.round((v1-v0)/.55);for(let i=0;i<n;i++){const y0=v0+(v1-v0)*i/n,y1=v0+(v1-v0)*(i+1)/n;o.rect('door',a,y0+.012,b,y1-.012,z+(i%2)*.004,c,.82+.1*(i/n),.92);o.rect('black',a,y1-.012,b,y1+.012,z-.012,DARK)}if(D.lite){const y0=v0+(v1-v0)*(Math.floor(n*.55))/n+.1,k=Math.round(w/.9);for(let i=0;i<k;i++)o.rect('glass',a+w*(i+.15)/k,y0,a+w*(i+.85)/k,y0+.32,z+.012,GL(q,.2))}o.rect('black',a,v0,b,v0+.04,z+.01,DARK);return}
  o.rect('door',a,v0,b,v1,z,c,.78,1);if(K=='half')o.rect('glass',a+.14,v0+1.05,b-.14,v1-.14,z+.006,GL(q,.5));
  o.d(()=>{const pn=(x0,y0,x1,y1)=>{for(const [s,t,e,f] of [[x0,y0,x0+.02,y1],[x1-.02,y0,x1,y1],[x0,y0,x1,y0+.02],[x0,y1-.02,x1,y1]])o.rect('trim',s,t,e,f,z+.004,mul(c,.55))};
    if(K=='panel'){const h=v1-v0;for(const x of [a+.1,a+w/2+.03])for(const [s,e] of [[.12,.42],[.48,.76],[.81,.94]])pn(x,v0+h*s,x+w/2-.13,v0+h*e);if(D.fan)o.rect('glass',a+.14,v1-.42,b-.14,v1-.12,z+.006,GL(q,.5))}if(K=='half'){pn(a+.14,v0+.14,b-.14,v0+.92);o.rect('door',(a+b)/2-.012,v0+1.05,(a+b)/2+.012,v1-.14,z+.01,c)}
    if(K=='storm'||D.storm){const y=z+.05;for(const [s,t,e,f] of [[a,v0,a+.07,v1],[b-.07,v0,b,v1],[a,v0,b,v0+.3],[a,v1-.08,b,v1],[a,v0+1.0,b,v0+1.06]])o.rect('trim',s,t,e,f,y,D.sc??[.7,.7,.68]);o.rect('glass',a+.07,v0+1.06,b-.07,v1-.08,y-.01,GL(q,.4))}
    if(K=='steel'){o.box('metal',a+.08,v0+1,z,a+.2,v0+1.06,z+.05,STEEL);o.rect('trim',a+.0,v0,b,v0+.22,z+.004,mul(c,.7))}else o.box('metal',b-.12,v0+.98,z,b-.07,v0+1.04,z+.06,[.35,.28,.14])})}
// ---------- cornices along the top of a wall 0..L ----------
export function cornice(o,L,H,kind,c,wm,wc,E=[.25,.25]){const [l,r]=E,B=(...a)=>o.box('trim',...a,B_);
  if(o.far){const h=kind=='bracket'?.9:kind=='corbel'?.5:.18,w=kind=='bracket'?.55:kind=='corbel'?.2:.08;o.box(kind=='corbel'?wm:'trim',-l*.5,H-h,0,L+r*.5,H+.12,w,kind=='corbel'?mul(wc,.9):c,B_);return}
  if(kind=='bracket'){B(-l*.2,H-.92,0,L+r*.2,H-.82,.16,c);B(-.02,H-.82,0,L+.02,H-.06,.07,mul(c,.92));const n=Math.max(3,Math.round(L/.92));for(let i=0;i<=n;i++){const x=.12+(L-.24)*i/n;for(const e of i%1?[0]:[-.10,.10]){B(x+e-.045,H-.30,0,x+e+.045,H-.03,.50,c);B(x+e-.04,H-.52,0,x+e+.04,H-.30,.30,c);B(x+e-.035,H-.78,0,x+e+.035,H-.52,.15,c)}}
    B(-l,H-.03,0,L+r,H+.10,.66,c);B(-l-.05,H+.10,-.2,L+r+.05,H+.20,.74,c);o.rect('trim',.1,H-.7,L-.1,H-.62,.075,mul(c,.7))}
  else if(kind=='dentil'){B(-.01,H-.62,0,L+.01,H-.50,.10,c);const n=Math.round(L/.24);o.d(()=>{for(let i=0;i<n;i++)B(L*i/n+.05,H-.30,0,L*i/n+.16,H-.17,.17,c)});B(-l*.4,H-.5,0,L+r*.4,H-.30,.08,mul(c,.95));B(-l*.7,H-.17,0,L+r*.7,H-.04,.30,c);B(-l,H-.04,-.2,L+r,H+.07,.42,c)}
  else if(kind=='corbel'){for(let i=0;i<4;i++)o.box(wm,0,H-.62+.13*i,0,L,H-.49+.13*i,.035*(i+1),mul(wc,.94+.03*i),B_|L_|R_);const n=Math.round(L/.46);for(let i=0;i<n;i++){const x=(i+.5)*L/n;o.box(wm,x-.11,H-.94,0,x+.11,H-.62,.10,wc,B_);o.d(()=>o.box(wm,x-.07,H-1.05,0,x+.07,H-.94,.055,wc,B_))}B(-.03,H-.10,-.28,L+.03,H+.02,.19,mul(c,.8))}
  else if(kind=='step'){const m=L*.5;o.box(wm,m-L*.22,H,-.28,m+L*.22,H+.5,0,wc,0);B(m-L*.22-.05,H+.5,-.32,m+L*.22+.05,H+.58,.06,mul(c,.85));B(-.03,H-.06,-.3,L+.03,H+.03,.07,mul(c,.85));o.box(wm,0,H-.75,0,L,H-.63,.05,mul(wc,1.05),B_)}
  else B(-.03,H-.07,-.3,L+.03,H+.03,.06,mul(c,.85))}
// ---------- shop fronts: ground floor of a brick block, width L, height h ----------
export function shopfront(o,L,h,S,q){const c=S.c,T=S.trim,B=(...a)=>o.box('trim',...a),K=S.style,G=k=>GL(q,.55,1),n=S.n??Math.max(1,Math.round(L/3.6)),bw=L/n,dn=Math.min(n-1,S.door??n>>1),sg=h-.78;
  if(o.far){o.rect('trim',0,0,L,h,.02,c,.7,.95);o.rect('glass',.25,.6,L-.25,sg-.1,.2,GL(q,.7,1));if(S.sign)o.pic(S.sign,L/2-Math.min(2.4,L*.45),sg+.05,L/2+Math.min(2.4,L*.45),sg+.65,.26);return}
  const stair=S.stair&&L>5.2?1.15:0,x0=stair,X=L-stair; // narrow door to the rooms upstairs
  if(stair){o.rect('trim',0,2.55,.14,sg,.03,c);o.rect('trim',0,0,.14,2.55,.03,c);o.rect('trim',1.04,0,stair,sg,.03,c);door(o,.14,1.04,.04,2.12,{c:S.sc,trim:T,kind:'half',cas:0,rev:.35},q);o.rect('trim',.14,2.12,1.04,2.2,.0,T);o.rect('glass',.14,2.2,1.04,2.7,-.1,GL(q,.5));o.rect('trim',.14,2.7,1.04,sg,.01,c);o.d(()=>{if(S.num)num(o,S.num,.59,2.45,.17,-.085)})}
  const bx=i=>x0+X/n*i,W=X/n;
  if(K=='hist'){B(0,h-.74,0,L,h-.16,.08,c,B_);B(-.02,h-.16,0,L+.02,h-.03,.30,T);B(-.01,h-.24,0,L+.01,h-.16,.18,T);B(-.01,h-.82,0,L+.01,h-.74,.14,T);
    for(let i=0;i<=n;i++){const x=Math.min(L-.15,Math.max(x0+.15,bx(i)));B(x-.15,0,-.35,x+.15,h-.82,.07,c);o.d(()=>{B(x-.18,0,0,x+.18,.3,.11,T);B(x-.18,h-1.06,0,x+.18,h-.82,.12,T);B(x-.08,.45,0,x+.08,h-1.3,.085,mul(c,1.25))})}
    for(let i=0;i<n;i++){const a=bx(i)+(i?.15:.3),b=bx(i+1)-(i==n-1?.3:.15),top=h-.82,tr=S.tr?top-.68:top;
      if(S.tr){B(a,tr-.045,-.16,b,tr+.045,-.02,T);if(S.tr==2)o.rect('trim',a,tr+.045,b,top,-.1,mul(c,.9));else{o.rect(S.tr==3?'glassbrick':'glass',a,tr,b,top,-.1,S.tr==3?[.75,.8,.76]:G());o.d(()=>{const k=Math.round((b-a)/.6);for(let j=1;j<k;j++){const x=a+(b-a)*j/k;B(x-.016,tr,-.1,x+.016,top,-.05,T)}})}}
      if(i==dn){const m=(a+b)/2,d=.5;o.rect('concrete',a,-.02,b,.0,0,[.8,.8,.8]);o.poly('concrete',[[a,.03,.02],[b,.03,.02],[b,.03,-1.25],[a,.03,-1.25]],[.62,.60,.56]);o.poly('trim',[[a,tr,-1.25],[b,tr,-1.25],[b,tr,-.05],[a,tr,-.05]],mul(T,.6));
        for(const [p,r,s] of [[a,m-d,0],[b,m+d,1]]){const Q=(y0,y1)=>s?[[r,y0,-1.2],[p,y0,-.1],[p,y1,-.1],[r,y1,-1.2]]:[[p,y0,-.1],[r,y0,-1.2],[r,y1,-1.2],[p,y1,-.1]];o.poly('glass',Q(.55,tr),G());o.poly('trim',Q(0,.55),mul(c,.8));o.d(()=>{o.bar('trim',[p,.56,-.09],[r,.56,-1.19],.03,T,4)})}
        for(const x of [m-d,m+d])B(x-.05,0,-1.3,x+.05,tr,-1.1,T);o.push(0,0,-1.17);door(o,m-d+.05,m+d-.05,.04,2.15,{c:S.sc,trim:T,kind:S.dk??'half',cas:0,rev:.04,pic:S.open},q);o.rect('glass',m-d+.05,2.25,m+d-.05,tr,-.04,G());o.pop();B(m-d,2.15,-1.24,m+d,2.25,-1.14,T);o.shop?.(m)}
      else{B(a,0,-.2,b,.55,-.03,c);B(a,.55,-.2,b,.62,.05,T);o.d(()=>B(a+.12,.1,-.03,b-.12,.45,.0,mul(c,1.2)));o.rect('glass',a,.62,b,tr,-.1,G());if(b-a>2.2){const m=(a+b)/2;B(m-.025,.62,-.1,m+.025,tr,-.04,T)}o.d(()=>{if(S.wt&&q()<.6)o.pic(S.wt,(a+b)/2-.7,1.75,(a+b)/2+.7,1.95,-.092);if(q()<.5)o.pic(S.posters?.[q()*S.posters.length|0],a+.12+q()*.3,.8,a+.5+q()*.2,1.35,-.09)})}}}
  else if(K=='alum'){ // 1960s-80s flat aluminium front under a panel band
    const al=S.al??GALV,sill=S.sill??.32,top=h-1.05,sw=.22;o.rect(S.pm??'trim',0,top,L,h,.07,c,.9,1);o.box(S.pm??'trim',0,top-.02,-.1,L,top,.07,mul(c,.7),F_|B_);B(-.01,h-.05,0,L+.01,h+.04,.12,al);if(S.ribs)o.d(()=>{const k=L/.2|0;for(let i=0;i<k;i++)o.box('metal',L*i/k,top+.02,.07,L*i/k+.05,h-.06,.095,mul(c,.92),B_|T_|D_)});
    o.rect(S.bm??'brick',x0,0,x0+sw,top,.0,S.bc??[.8,.75,.72],.65,1);o.rect(S.bm??'brick',L-sw,0,L,top,.0,S.bc??[.8,.75,.72],.65,1);const a=x0+sw,b=L-sw,k=Math.max(2,Math.round((b-a)/1.35)),e=(b-a)/k,di=S.dl?0:k-1;
    o.rect(S.bm??'trim',a,0,b,sill,-.05,S.bc??c,.6,.85);o.box('metal',a,sill,-.12,b,sill+.06,-.02,al,B_);o.rect('metal',a,top-.07,b,top,-.05,al);
    for(let i=0;i<k;i++){const u=a+e*i;if(i==di){door(o,u+.05,u+e-.05,.03,2.12,{c:al,trim:al,kind:'glass',cas:0,rev:.1,pic:S.open},q);o.rect('glass',u,2.2,u+e,top,-.1,G());o.box('metal',u,2.12,-.12,u+e,2.2,-.03,al,B_);o.shop?.(u+e/2)}else{o.rect('glass',u,sill,u+e,top,-.1,G());o.d(()=>{if(q()<.45)o.pic(S.posters?.[q()*S.posters.length|0],u+.15+q()*.3,sill+.3+q()*.5,u+.55+q()*.3,sill+.9+q()*.5,-.092)})}o.box('metal',u-.025,0,-.12,u+.025,top,-.03,al,B_)}
    o.box('metal',b-.03,0,-.12,b,top,-.03,al,B_);o.d(()=>{if(S.wt)o.pic(S.wt,a+e*(S.dl?1:0)+.15,1.5,a+e*(S.dl?1:0)+1.5,1.7,-.09)})}
  else{ // filled in: smaller windows set in later brick, stucco or boards
    const m=S.pm??'brick',w=S.pc??[.9,.8,.75],ops=[],dx=S.dl?x0+.5:L-1.5;ops.push({a:dx,b:dx+.98,c:.04,d:2.14});const s0=S.dl?dx+1.6:x0+.55,s1=S.dl?L-.55:dx-.6,k=Math.max(1,Math.round((s1-s0)/2.5));for(let i=0;i<k;i++)ops.push({a:s0+(s1-s0)*i/k+.12,b:s0+(s1-s0)*(i+1)/k-.12,c:.95,d:2.45,w:1});
    wall(o,m,w,x0,L,0,h-.82,ops);for(const p of ops)if(p.w)window(o,p,{m,c:w,rev:.1,trim:T,kind:'pic',lit:.6,shop:1,hood:m=='brick'?'steel':0,hc:T},q);else{door(o,p.a,p.b,p.c,p.d,{c:S.sc,trim:T,kind:S.dk??'half',rev:.1,cas:.07},q);o.shop?.(p.a+.5)}
    B(0,h-.82,0,L,h-.1,.07,c,B_);B(-.01,h-.12,0,L+.01,h-.02,.16,T)}
  // name over the shop
  if(S.sign){const w=Math.min(L*.82,K=='alum'?4.6:4.9),y=K=='alum'?h-.80:h-.70,ht=w/8,yy=y+(.5-ht)/2,z=K=='alum'?.07:.08,m=L/2+(stair?.3:0);if(S.box){B(m-w/2-.05,yy-.05,z,m+w/2+.05,yy+ht+.05,z+.16,mul(T,.7),B_);o.pic(S.sign,m-w/2,yy,m+w/2,yy+ht,z+.165,.95,S.lit?'signlit':'signtex')}else{if(S.boardbg)o.board('trim',m-w/2-.06,yy-.05,m+w/2+.06,yy+ht+.05,z+.03,T,z);o.pic(S.sign,m-w/2,yy,m+w/2,yy+ht,z+(S.boardbg?.038:.008))}
    o.d(()=>{if(S.goose)for(const s of w>3?[-.3,.3]:[0]){const x=m+s*w;o.bar('metal',[x,h+.05,.1],[x,h+.28,.45],.013,DARK,5);o.bar('metal',[x,h+.28,.45],[x,h+.12,.62],.013,DARK,5);o.box('metal',x-.09,h+.02,.54,x+.09,h+.12,.70,DARK,0);o.rect('globe',x-.04,h+.0,x+.04,h+.02,.62,[1,1,1])}})}
  if(S.awn)awning(o,x0+.1,L-.1,S.awY??h-.78,S.awn,q,S.awk);
  if(S.blade)o.d(()=>blade(o,S.bladeU??.35,h+.25,S.blade))}
export function blade(o,u,y,uv,s=.8){o.box('metal',u-.012,y+s+.06,0,u+.012,y+s+.085,s+.25,DARK,0);o.bar('metal',[u,y+s+.45,0],[u,y+s+.08,s*.9],.007,DARK,4);o.push(u+.025,y,.16+s,Math.PI/2);o.box('trim',0,0,-.05,s,s,0,[.12,.12,.12],F_|B_);o.pic(uv,0,0,s,s,.004);o.pop();o.push(u-.025,y,.16,-Math.PI/2);o.pic(uv,0,0,s,s,.004);o.pop()}
export function awning(o,a,b,y,cs,q,kind=0){const e=1.15,dr=.62,n=Math.max(1,Math.round((b-a)/.42)),one=cs.length<2;if(kind==1){ // small 1970s shingled mansard
    o.poly('shingle',[[a-.1,y-.45,.75],[b+.1,y-.45,.75],[b+.1,y+.55,.1],[a-.1,y+.55,.1]],cs[0]);for(const x of [a-.1,b+.1])o.poly('trim',x<a?[[x,y-.45,0],[x,y-.45,.75],[x,y+.55,.1],[x,y+.55,0]]:[[x,y-.45,.75],[x,y-.45,0],[x,y+.55,0],[x,y+.55,.1]],[.3,.28,.25]);o.poly('trim',[[a-.1,y-.45,0],[b+.1,y-.45,0],[b+.1,y-.45,.75],[a-.1,y-.45,.75]],[.35,.33,.3]);return}
  for(let i=0;i<(one?6:n);i++){const m=one?6:n,x0=a+(b-a)*i/m,x1=a+(b-a)*(i+1)/m,c=mul(cs[i%cs.length],.9+.12*q()),s0=.03*Math.sin(i/m*9),s1=.03*Math.sin((i+1)/m*9);o.poly('cloth',[[x0,y-dr+s0,e],[x1,y-dr+s1,e],[x1,y,.04],[x0,y,.04]],c,[.72,.72,1,1]);o.poly('cloth',[[x0,y-dr-.22+s0,e+.01],[x1,y-dr-.22+s1,e+.01],[x1,y-dr+s1,e],[x0,y-dr+s0,e]],c,[.6,.6,.75,.75])}
  for(const x of [a,b]){const P=[[x,y-dr,e],[x,y,.04],[x,y-dr,.04]];o.poly('cloth',x==a?[P[2],P[0],P[1]]:[P[0],P[2],P[1]],mul(cs[0],.8));o.d(()=>o.bar('metal',[x,y-dr,.02],[x,y-dr,e],.012,STEEL,4))}}
// digits from the sign sheet: slot o.digits
export function num(o,s,x,y,h,w,dark=1){const D=o.digits;if(!D)return;s=String(s).split('-')[0].replace(/\D/g,'');const k=h*.62,u=(D[2]-D[0])/10;for(let i=0;i<s.length;i++){const d=+s[i],a=x+(i-s.length/2)*k;o.pic([D[0]+u*d,D[1],D[0]+u*(d+1),D[3]],a,y,a+k,y+h,w,dark)}}
// ---------- things fixed to walls ----------
export const downspout=(o,x,y0,y1,c,q)=>{const k=q?.()<.25;o.box('trim',x-.04,y0+(k?.6:.25),.02,x+.04,y1,.09,c,B_);if(o.far)return;o.d(()=>{if(!k)o.poly('trim',[[x-.04,y0+.05,.32],[x+.04,y0+.05,.32],[x+.04,y0+.27,.09],[x-.04,y0+.27,.09]],c);else o.bar('black',[x,y0+.6,.05],[x+.05,y0+.02,.22],.045,DARK,6);for(let y=y0+1.2;y<y1;y+=2.2)o.box('trim',x-.055,y,.02,x+.055,y+.03,.095,mul(c,.8),B_)})};
export const meters=(o,x,y,n,q)=>o.d(()=>{for(let i=0;i<n;i++){const u=x+i*.32;o.box('metal',u-.11,y,.0,u+.11,y+.38,.10,GALV,B_);o.bar('metal',[u,y+.24,.10],[u,y+.24,.18],.075,[.5,.53,.53],10);o.rect('trim',u-.05,y+.19,u+.05,y+.29,.182,[.75,.76,.74])}o.bar('metal',[x,y,.05],[x,o.g-.1,.05],.022,GALV,5)});
export const mast=(o,x,y,top)=>{if(o.far)return;o.bar('metal',[x,y,.06],[x,top,.06],.028,GALV,6);o.d(()=>{o.bar('metal',[x,top,.06],[x,top+.08,.12],.05,GALV,6);for(let k=y+.6;k<top;k+=1.5)o.box('metal',x-.06,k,0,x+.06,k+.03,.09,GALV)})};
export const gas=(o,x,q)=>o.d(()=>{const g=o.g;o.bar('metal',[x,g-.1,.16],[x,g+.55,.16],.018,[.35,.36,.34],5);o.box('metal',x-.02,g+.45,.05,x+.26,g+.72,.27,[.47,.49,.47],0);o.bar('metal',[x+.24,g+.55,.16],[x+.24,g+.95,.16],.018,[.35,.36,.34],5);o.bar('metal',[x+.24,g+.95,.16],[x+.24,g+.95,-.02],.018,[.35,.36,.34],5);o.bar('metal',[x,g+.62,.16],[x-.12,g+.62,.16],.05,[.4,.42,.4],7)});
export const vent=(o,x,y,q)=>o.d(()=>{const c=mul([.6,.58,.54],.8+.3*q());o.box('trim',x-.11,y,.0,x+.11,y+.2,.05,c);for(let i=0;i<3;i++)o.rect('black',x-.08,y+.035+i*.055,x+.08,y+.055+i*.055,.053,DARK)});
export const cable=(o,x,y0,y1,q)=>o.d(()=>{let u=x;for(let y=y0;y<y1;y+=1.1){const t=x+(q()-.5)*.05;o.bar('black',[u,y,.012],[t,Math.min(y1,y+1.1),.012],.0055,DARK,3);u=t}});
export const wlight=(o,x,y,k=0)=>o.d(()=>{o.box('metal',x-.06,y,.0,x+.06,y+.1,.07,DARK);if(k){o.box('metal',x-.13,y-.02,.0,x+.13,y+.14,.16,[.2,.18,.15]);o.rect('globe',x-.11,y+.0,x+.11,y+.1,.162,[1,1,1])}else{o.box('globe',x-.05,y-.15,.02,x+.05,y,.12,[1,1,1],T_);o.box('metal',x-.06,y-.17,.01,x+.06,y-.15,.13,DARK)}});
export const dish=(o,x,y,w,q)=>o.d(()=>{const a=.35+.2*q(),n=10,P=[];for(let i=0;i<n;i++){const t=i/n*6.283;P.push([x+Math.cos(t)*.27,y+.35+Math.sin(t)*.30*Math.cos(a),w+.28+Math.sin(t)*-.3*Math.sin(a)])}o.poly('trim',P,[.5,.5,.5]);o.poly('trim',P.slice().reverse(),[.3,.3,.3]);o.bar('metal',[x,y,w],[x,y+.33,w+.22],.02,GALV,5);o.bar('metal',[x,y+.15,w+.24],[x,y+.22,w+.62],.01,GALV,4);o.box('trim',x-.04,y+.18,w+.6,x+.04,y+.26,w+.7,[.4,.4,.4],0)});
export function fireEscape(o,x0,w,floors,q){const c=[.10,.085,.075]; // iron balconies joined by steep ladders
  const L=(p,q_,r=.016)=>o.bar('metal',p,q_,r,c,4);for(let i=0;i<floors.length;i++){const y=floors[i]-.05,d=1.0;o.box('metal',x0,y-.05,.02,x0+w,y,d,c,B_);o.d(()=>{for(let k=0;k<=1;k++){L([x0,y+1-k*.45,d],[x0+w,y+1-k*.45,d]);for(const x of [x0,x0+w])L([x,y+1-k*.45,0],[x,y+1-k*.45,d])}for(let x=x0;x<=x0+w+.01;x+=.28)L([x,y,d],[x,y+1,d],.008)});for(const x of [x0+.1,x0+w-.1])L([x,y-.05,d-.1],[x,y-.85,.03]);
    if(i){const y0=floors[i-1]-.05,s=i%2,a=s?x0+.5:x0+w-.5,b=s?x0+w-.6:x0+.6;for(const z of [.45,.95]){L([a,y0,z],[b,y,z],.03);o.d(()=>L([a,y0+.9,z],[b,y+.9,z]))}o.d(()=>{const n=Math.round((y-y0)/.24);for(let k=1;k<n;k++){const t=k/n;o.box('metal',a+(b-a)*t-.09,y0+(y-y0)*t-.01,.45,a+(b-a)*t+.09,y0+(y-y0)*t+.01,.95,c,0)}})}else o.d(()=>{for(const x of [x0+.5,x0+.9])L([x,y-2.2,d-.05],[x,y+.9,d-.05]);for(let k=0;k<9;k++)L([x0+.5,y-2.1+k*.27,d-.05],[x0+.9,y-2.1+k*.27,d-.05],.009)})}}
// ---------- roof plant ----------
export function hvac(o,x,y,z,s,q){const c=mul([.55,.55,.52],.75+.35*q()),w=1.5*s,d=1.0*s,h=.9*s;o.box('metal',x-w/2,y+.15,z-d/2,x+w/2,y+.15+h,z+d/2,c,D_);if(o.far)return;o.d(()=>{o.box('black',x-w/2+.1,y,z-d/2+.1,x+w/2-.1,y+.15,z+d/2-.1,DARK,T_|D_);for(let i=0;i<6;i++)o.rect('black',x-w/2+.1,y+.3+i*.1*s,x-.05,y+.34+i*.1*s,z+d/2+.004,DARK);o.bar('metal',[x+w*.22,y+.15+h,z],[x+w*.22,y+.25+h,z],.3*s,STEEL,12);o.bar('metal',[x-w/2,y+.4,z],[x-w/2-.9,y+.06,z+.1],.03,STEEL,5)})}
export const stack=(o,x,y,z,h,r=.05,c=STEEL)=>{if(o.far&&r<.12)return;o.bar('metal',[x,y-.3,z],[x,y+h,z],r,c,o.far?4:8);if(r>.09)o.bar('metal',[x,y+h,z],[x,y+h+.05,z],r*1.7,c,8)};
export function chimney(o,x,y0,y1,z,w,d,c,m='brick',q){o.box(m,x-w/2,y0,z-d/2,x+w/2,y1-.18,z+d/2,c,T_|D_);if(o.far)return;o.box(m,x-w/2-.04,y1-.32,z-d/2-.04,x+w/2+.04,y1-.12,z+d/2+.04,mul(c,.86),D_);o.box('concrete',x-w/2-.06,y1-.12,z-d/2-.06,x+w/2+.06,y1-.04,z+d/2+.06,[.62,.6,.56],0);const k=q?.()??0;o.bar(k<.5?'metal':'rust',[x,y1-.04,z],[x,y1+.28,z],.10,k<.5?GALV:[.7,.5,.4],8);if(k<.5)o.box('metal',x-.16,y1+.3,z-.16,x+.16,y1+.33,z+.16,STEEL,0)}
// ---------- pitched roofs over a rectangle in the current frame (u across, w depth), eave height y ----------
export function slab(o,m,P,c,th,tc,k){o.poly(m,P,c,k);if(o.far)return;const n=P.length;o.poly('trim',P.map(p=>[p[0],p[1]-th,p[2]]).reverse(),mul(tc,.55));for(let i=0;i<n;i++){const a=P[i],b=P[(i+1)%n];o.poly('trim',[[a[0],a[1]-th,a[2]],[b[0],b[1]-th,b[2]],b,a],tc)}}
// ridge along 'w' (gable faces the street) or 'u'. ends: gable walls to draw [front/right, back/left]
export function gable(o,u0,u1,w0,w1,y,sl,R){if(R.axis=='u'){o.push((u0+u1)/2,0,(w0+w1)/2,Math.PI/2);const a=(w1-w0)/2,b=(u1-u0)/2;gable(o,-a,a,-b,b,y,sl,{...R,axis:'w',eo:R.eo&&[R.eo[1],R.eo[0]]});o.pop();return}
  const e=R.e??.4,g=R.ge??.3,X=(u0+u1)/2,h=(u1-u0)/2,z=y+h*sl,lo=y-e*sl,c=R.c,t=R.trim,th=.13,a=w0-(R.ends?.[1]===0?0:g),b=w1+(R.ends?.[0]===0?0:g),k=[.86,.86,1.03,1.03],ov=.1;
  slab(o,R.m??'shingle',[[u0-e,lo+ov,b],[X,z+ov,b],[X,z+ov,a],[u0-e,lo+ov,a]],c,th,t,[.86,1.03,1.03,.86]);slab(o,R.m??'shingle',[[u1+e,lo+ov,a],[X,z+ov,a],[X,z+ov,b],[u1+e,lo+ov,b]],c,th,t,[.86,1.03,1.03,.86]);
  for(const [f,w,q] of [[1,w1,0],[-1,w0,1]]){if(R.ends?.[q]===0)continue;const P=[[u0,y,w],[u1,y,w],[X,z,w]];o.poly(R.wm,f>0?P:[P[1],P[0],P[2]],R.wc,[.98,.98,.82])
    if(!o.far){const s=w+f*(g+.012);for(const d of [-1,1]){const E=d<0?u0-e:u1+e,Q=[[E,lo+ov-th-.05,s],[X,z+ov-th-.05,s],[X,z+ov+.01,s],[E,lo+ov+.01,s]],n=d*f<0?Q:[Q[1],Q[0],Q[3],Q[2]];o.poly('trim',n,t)}
      if(R.ret)for(const d of [-1,1]){const E=d<0?u0-e:u1+e;o.box('trim',Math.min(E,E-d*(e+.75)),lo-.08,f>0?w-.02:w-g,Math.max(E,E-d*(e+.75)),lo+.16,f>0?w+g:w+.02,t,0)}}}
  if(!o.far&&R.gut!==0)for(const d of [-1,1]){const x=d<0?u0-e:u1+e;o.box('trim',d<0?x-.11:x,lo-.05,a+.05,d<0?x:x+.11,lo+.07,b-.05,R.gc??t,T_);}
  o.d(()=>o.box(R.m=='metalroof'?'metal':'shingle',X-.1,z+ov-.02,a,X+.1,z+ov+.035,b,mul(c,.8),D_))}
export function hip(o,u0,u1,w0,w1,y,sl,R){const e=R.e??.5;u0-=e;u1+=e;w0-=e;w1+=e;const U=u1-u0,W=w1-w0,h=Math.min(U,W)/2,z=y+h*sl,X=(u0+u1)/2,Z=(w0+w1)/2,c=R.c,m=R.m??'shingle',ov=0,A=[u0,y,w1],B=[u1,y,w1],C=[u1,y,w0],D=[u0,y,w0];const [p,q]=U>=W?[[u0+h,z,Z],[u1-h,z,Z]]:[[X,z,w1-h],[X,z,w0+h]],K=[.86,.86,1.03,1.03],k=[.86,.86,1.03];
  if(U>=W){o.poly(m,[A,B,q,p],c,K);o.poly(m,[C,D,p,q],c,K);o.poly(m,[B,C,q],c,k);o.poly(m,[D,A,p],c,k)}else{o.poly(m,[A,B,p],c,k);o.poly(m,[C,D,q],c,k);o.poly(m,[B,C,q,p],c,K);o.poly(m,[D,A,p,q],c,K)}
  if(o.far)return z;o.poly('trim',[D,C,B,A].map(p=>[p[0],p[1]-.02,p[2]]),mul(R.trim,.55));const g=R.gc??R.trim;for(const [a0,a1,b0,b1] of [[u0,u1,w1,w1+.1],[u0,u1,w0-.1,w0],[u0-.1,u0,w0,w1],[u1,u1+.1,w0,w1]])o.box('trim',a0,y-.15,b0,a1,y+.02,b1,g,0);return z}
// ---------- porches ----------
export function railing(o,a,b,y,w,c,q,k=0){if(b-a<.35||o.far)return;const h=.86;o.box('trim',a,y+h-.05,w-.045,b,y+h,w+.045,c,0);o.d(()=>{o.box('trim',a,y+.09,w-.025,b,y+.14,w+.025,c,0);const n=Math.round((b-a)/(k?.3:.135));for(let i=1;i<n;i++){if(q()<.015)continue;const x=a+(b-a)*i/n;o.box('trim',x-.017,y+.14,w-.017,x+.017,y+h-.05,w+.017,c,T_|D_)}})}
export function post(o,x,y0,y1,w,kind,c,q){const B=(m,r,a,b,d=c)=>o.box(m,x-r,a,w-r,x+r,b,w+r,d,0);if(o.far){B('trim',kind>1?.16:.07,y0,y1);return}
  if(kind==0){B('trim',.05,y0,y0+.75);o.bar('trim',[x,y0+.75,w],[x,y1-.35,w],.042,c,8);B('trim',.05,y1-.35,y1);o.d(()=>{for(const y of [.8,.95])o.bar('trim',[x,y0+y,w],[x,y0+y+.04,w],.06,c,8);for(const s of [-1,1])o.poly('trim',s<0?[[x-.4,y1,w],[x,y1-.38,w],[x,y1,w]]:[[x,y1-.38,w],[x+.4,y1,w],[x,y1,w]],c)})}
  else if(kind==1){B('trim',.055,y0,y1);o.d(()=>{B('trim',.075,y0,y0+.12);B('trim',.075,y1-.1,y1)})}
  else if(kind==2){B('trim',.10,y0,y1);B('trim',.14,y0,y0+.18);B('trim',.14,y1-.14,y1)} // boxed square column
  else if(kind==3){o.box('brick',x-.23,y0-.6,w-.23,x+.23,y0+.95,w+.23,[.85,.78,.74],D_|T_);o.box('concrete',x-.27,y0+.95,w-.27,x+.27,y0+1.03,w+.27,[.75,.74,.7],0);const t=.15,b=.10,a=y0+1.03;for(let s=0;s<4;s++){o.push(x,0,w,s*Math.PI/2);o.poly('trim',[[-t,a,t],[t,a,t],[b,y1,b],[-b,y1,b]],c);o.pop()}} // tapered post on a brick pier
  else{o.bar('trim',[x,y0,w],[x,y1,w],.13,c,12);B('trim',.17,y0,y0+.1);B('trim',.17,y1-.12,y1)}}
export function steps(o,a,b,y,w,g,q,m='concrete',rail=1){const n=Math.max(1,Math.ceil((y-g)/.19)),r=(y-g)/n,t=.28,c=m=='wood'?mul([.72,.92,1.15],.62+.3*q()):[.8,.79,.76];if(o.far)return n*t;for(let i=0;i<n;i++)o.box(m,a,m=='wood'?y-r*(i+1)-.04:g-.3,w+t*i,b,y-r*(i+1)+(m=='wood'?0:0)+.0,w+t*(i+1),c,B_|(m=='wood'?0:D_));
  if(m=='wood'){for(const x of [a+.02,b-.02]){const P=[[x,g-.1,w],[x,g-.1,w+t*n],[x,g+.08,w+t*n],[x,y-.08,w]];o.poly('wood',P,mul(c,.8));o.poly('wood',P.slice().reverse(),mul(c,.7))}for(let i=0;i<n;i++)o.rect('black',a+.03,y-r*(i+1)-r,b-.03,y-r*(i+1)-.03,w+t*(i+1)-.05,[.07,.065,.06])};if(rail&&n>2)o.d(()=>{const k=q()<.6?DARK:[.6,.6,.57];for(const x of rail>1?[a+.05,b-.05]:[b-.05]){o.bar('metal',[x,y+.85,w-.02],[x,g+.85,w+t*n-.1],.02,k,5);o.bar('metal',[x,g-.1,w+t*n-.1],[x,g+.85,w+t*n-.1],.018,k,5);o.bar('metal',[x,y-.1,w],[x,y+.85,w],.018,k,5)}});return n*t}
