// Road traffic, logic only (no drawing): the lane network made from D.roads, signals, stop signs, rail crossings,
// cars and city buses. Distances along a lane are measured at the FRONT BUMPER. Nothing here needs three.js.
import {D,BOUNDS,rng,segDist,floorAt,hash} from './world.js';
// sizes match tools/vehicles.py: L length, W width, wf/wr axle positions ahead of/behind the middle, r wheel radius, tx half track, e driver's eye [x right,y,forward], k weight in the mix
export const SPEC={
  sedan:{L:4.82,W:1.83,H:1.46,wf:1.42,wr:-1.36,r:.325,tx:.775,e:[-.36,1.15,.12]},
  suv:{L:4.70,W:1.88,H:1.73,wf:1.40,wr:-1.31,r:.365,tx:.79,e:[-.37,1.42,.12]},
  pickup:{L:5.78,W:2.0,H:1.88,wf:1.84,wr:-1.78,r:.39,tx:.845,e:[-.40,1.52,.42]},
  minivan:{L:5.08,W:1.96,H:1.76,wf:1.60,wr:-1.44,r:.34,tx:.82,e:[-.40,1.42,.52]},
  hatch:{L:4.05,W:1.68,H:1.44,wf:1.27,wr:-1.23,r:.295,tx:.715,e:[-.34,1.14,.02]},
  truck:{L:7.6,W:2.42,H:3.25,wf:2.70,wr:-1.85,r:.42,tx:.96,e:[-.55,1.95,1.9]},
  bus:{L:12.1,W:2.55,H:3.15,wf:3.35,wr:-2.75,r:.48,tx:1.08,e:[-.7,2.0,5.2]}};
const turn=a=>Math.atan2(Math.sin(a),Math.cos(a)),hyp=Math.hypot;
const plen=p=>{let l=0;for(let i=1;i<p.length;i++)l+=hyp(p[i][0]-p[i-1][0],p[i][1]-p[i-1][1]);return l};
// even spacing (about ds metres) along a line
export function resample(p,ds=1){const L=plen(p),n=Math.max(2,Math.round(L/ds)),o=[];let i=1,a=0,l=hyp(p[1][0]-p[0][0],p[1][1]-p[0][1]);for(let k=0;k<=n;k++){const s=L*k/n;while(i<p.length-1&&a+l<s){a+=l;i++;l=hyp(p[i][0]-p[i-1][0],p[i][1]-p[i-1][1])}const t=l?Math.min(1,(s-a)/l):0;o.push([p[i-1][0]+(p[i][0]-p[i-1][0])*t,p[i-1][1]+(p[i][1]-p[i-1][1])*t])}return o}
// rounds corners but keeps the two ends
export function smooth(p,r=4,it=2){let q=p;for(let k=0;k<it;k++){const n=q.length;q=q.map((c,i)=>{const w=Math.min(r,i,n-1-i);if(!w)return c;let x=0,z=0,m=0;for(let j=-w;j<=w;j++){const g=1-Math.abs(j)/(w+1);x+=q[i+j][0]*g;z+=q[i+j][1]*g;m+=g}return[x/m,z/m]})}return q}
const clsOf=r=>({3:1,4:2,5:3,7:4,0:5})[r.nfc]??5;
// travel lane centre, metres right of the road's centre line (matches the paint in ground.js; E Cross in Depot Town has angled parking)
export const laneOffset=(w,x=1e9,z=0)=>w<10?w/4:w<14?(x>-58&&x<93&&Math.abs(z-12)<9?1.9:w/2-2):4.3;
// which side of a local street has parked cars: 1 right of the drawing direction, -1 left, 0 none
export const parkSide=r=>r.nfc==7&&r.w>=8.4&&r.n?(hash(r.p[0][0],r.p[0][1])<.5?1:-1):0;
let G=null;
// ---- network ----------------------------------------------------------------------------------
// nodes: {x,z,legs,sig,conns,res}. A lane or a connector through a junction ("seg"): {p points,L,v speeds,kind,zones,occ}
export function network(){if(G)return G;
  const inB=p=>p[0]>BOUNDS.x0+3&&p[0]<BOUNDS.x1-3&&p[1]>BOUNDS.z0+3&&p[1]<BOUNDS.z1-3,K=p=>Math.round(p[0]*2)+','+Math.round(p[1]*2);
  let E=[];for(const r of D.roads){if(r.w<5)continue;const q=resample(r.p,1);let a=0;while(a<q.length&&!inB(q[a]))a++;let b=q.length-1;while(b>a&&!inB(q[b]))b--;if(b-a<4)continue;const s=q.slice(a,b+1);E.push({r:[r],p:s,w:s.map(()=>r.w),pk:s.map(()=>parkSide(r)),v:s.map(()=>r.nfc==3?13:r.nfc==4?12:r.nfc==5?10.8:8.6),cls:clsOf(r),n:r.n,ea:a>0,eb:b<q.length-1})}
  const ends=()=>{const m=new Map();for(const e of E)for(const [k,p]of[[0,e.p[0]],[1,e.p.at(-1)]]){const q=K(p);let a=m.get(q);if(!a)m.set(q,a=[]);a.push([e,k])}return m};
  const rev=e=>({...e,p:[...e.p].reverse(),w:[...e.w].reverse(),pk:[...e.pk].reverse().map(x=>-x),v:[...e.v].reverse(),r:[...e.r].reverse(),ea:e.eb,eb:e.ea});
  // join pieces that simply continue one another
  const join=()=>{for(let go=true;go;){go=false;for(const [,v]of ends())if(v.length==2&&v[0][0]!==v[1][0]){const [a,ka]=v[0],[b,kb]=v[1],A=ka?a:rev(a),B=kb?rev(b):b,cat=k=>[...A[k],...B[k].slice(1)];E=E.filter(e=>e!==a&&e!==b);E.push({r:[...A.r,...B.r],p:cat('p'),w:cat('w'),pk:cat('pk'),v:cat('v'),cls:Math.min(A.cls,B.cls),n:A.n??B.n,ea:A.ea,eb:B.eb});go=true;break}}};
  join();
  // hairpin corners are too tight for two cars to pass (Maple St beside the Depot)
  E=E.filter(e=>{for(let i=8;i<e.p.length-8;i++){const a=e.p[i-6],b=e.p[i],c=e.p[i+6];if(Math.abs(turn(Math.atan2(c[0]-b[0],c[1]-b[1])-Math.atan2(b[0]-a[0],b[1]-a[1])))>1.75)return false}return true});
  // take away dead ends (cars never have to turn round), but keep roads that leave the map
  for(let go=true;go;){go=false;const m=ends(),k=E.filter(e=>{const a=m.get(K(e.p[0])).length,b=m.get(K(e.p.at(-1))).length;return(a>1||e.ea)&&(b>1||e.eb)&&(a>1||b>1)});if(k.length<E.length){E=k;go=true}}join();
  const nodes=[],lanes=[],conns=[],rails=railXings();
  for(const [,v]of ends()){const p=v[0][1]?v[0][0].p.at(-1):v[0][0].p[0],n={i:nodes.length,x:p[0],z:p[1],legs:[],conns:[],res:new Map(),sig:-1};nodes.push(n);
    for(const [e,end]of v){const P=end?[...e.p].reverse():e.p,q=P[Math.min(P.length-1,16)],leg={e,end,n,w:end?e.w.at(-1):e.w[0],cls:e.cls,h:Math.atan2(q[0]-p[0],q[1]-p[1]),trim:0};n.legs.push(leg);e[end?'lb':'la']=leg}
    let bd=9;D.signals.forEach((s,i)=>{const d=hyp(s[0]-n.x,s[1]-n.z);if(d<bd&&v.length>2){bd=d;n.sig=i}});
    for(const l of n.legs){for(const o of n.legs)if(o!==l){const a=Math.abs(turn(o.h-l.h));if(a<2.75)l.trim=Math.max(l.trim,(o.w/2+1.2+l.w/2*Math.abs(Math.cos(a)))/Math.max(.34,Math.sin(Math.max(a,.35))))}l.trim=n.legs.length>1?Math.min(27,Math.max(7,l.trim+3.6)):0}
    rules(n)}
  for(const e of E){const len=plen(e.p),t=e.la.trim+e.lb.trim,f=t>len-9?Math.max(.1,(len-9)/t):1,q=smooth(e.p,6,3);
    for(const dir of[0,1]){const R=a=>dir?[...a].reverse():a,P=R(q),w=R(e.w),pk=dir?R(e.pk).map(x=>-x):e.pk,vv=R(e.v),A=dir?e.lb:e.la,B=dir?e.la:e.lb;
      let of=w.map((x,i)=>pk[i]?(pk[i]>0?.72:2.48):laneOffset(x,P[i][0],P[i][1]));for(let k=0;k<3;k++)of=of.map((_,i)=>{let s=0,c=0;for(let j=Math.max(0,i-5);j<=Math.min(of.length-1,i+5);j++){s+=of[j];c++}return s/c});
      const o=P.map((c,i)=>{const a=P[Math.max(0,i-2)],b=P[Math.min(P.length-1,i+2)],l=hyp(b[0]-a[0],b[1]-a[1])||1;return[c[0]-(b[1]-a[1])/l*of[i],c[1]+(b[0]-a[0])/l*of[i]]});
      const i0=Math.round(A.trim*f),i1=o.length-1-Math.round(B.trim*f),g=seg(o.slice(i0,i1+1),'lane');
      Object.assign(g,{from:A.n,to:B.n,leg:B,cls:e.cls,road:R(e.r)[0],n:e.n,out:[],in:[],vm:vv.slice(i0,i1+1),w:w.slice(i0,i1+1),pk:pk.slice(i0,i1+1),of:of.slice(i0,i1+1),e});profile(g);g.i=lanes.length;lanes.push(g);B.in=g;A.out=g}}
  for(const n of nodes)for(const a of n.legs)for(const b of n.legs)if(a!==b&&a.in&&b.out&&!(n.legs.length>2&&Math.abs(turn(a.h-b.h))<.5)){
    const A=a.in,B=b.out,p0=A.p.at(-1),p1=B.p[0],t0=dirAt(A,A.L),t1=dirAt(B,0),d=hyp(p1[0]-p0[0],p1[1]-p0[1]),ang=turn(Math.atan2(-t1[0],-t1[1])-Math.atan2(-t0[0],-t0[1])),k=d*(.36+.10*Math.min(1.6,Math.abs(ang))),pts=[]; // ang > 0 is a left turn
    for(let i=0;i<=24;i++){const t=i/24,u=1-t,q=[p0,[p0[0]+t0[0]*k,p0[1]+t0[1]*k],[p1[0]-t1[0]*k,p1[1]-t1[1]*k],p1],w=[u*u*u,3*u*u*t,3*u*t*t,t*t*t];pts.push([0,1].map(c=>q.reduce((s,v,j)=>s+v[c]*w[j],0)))}
    const c=seg(resample(pts,.7),'conn');Object.assign(c,{node:n,a:A,b:B,ang,road:A.road,vcap:Math.abs(ang)<.3?12:Math.abs(ang)<.8?7.5:5.4});profile(c);conns.push(c);n.conns.push(c);A.out.push(c);B.in.push(c)}
  // two ways over the same junction conflict when they come closer than a car's width
  for(const n of nodes)for(const a of n.conns){a.hit=new Set();for(const b of n.conns)if(b!==a&&near2(a,b,3.0))a.hit.add(b)}
  for(const g of[...lanes,...conns])g.zones=zones(g,rails);
  return G={nodes,lanes,conns,rails,edges:E}}
function seg(p,kind){const L=plen(p);return{p,L,ds:L/(p.length-1),kind,occ:[]}}
export function posAt(g,s){const u=Math.min(g.p.length-1.0001,Math.max(0,s/g.ds)),i=u|0,f=u-i,a=g.p[i],b=g.p[i+1];return[a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f]}
export function dirAt(g,s){const a=posAt(g,Math.max(0,s-.8)),b=posAt(g,Math.min(g.L,s+.8)),l=hyp(b[0]-a[0],b[1]-a[1])||1;return[(b[0]-a[0])/l,(b[1]-a[1])/l]}
// highest comfortable speed at every point: limit, bends, and slowing in time for the bend
function profile(g){const n=g.p.length,v=new Float32Array(n),k=Math.max(1,Math.round(3/g.ds));for(let i=0;i<n;i++){const a=g.p[Math.max(0,i-k)],b=g.p[i],c=g.p[Math.min(n-1,i+k)],t=Math.abs(turn(Math.atan2(c[0]-b[0],c[1]-b[1])-Math.atan2(b[0]-a[0],b[1]-a[1]))),l=hyp(c[0]-a[0],c[1]-a[1])/2||1;v[i]=Math.min(g.vm?.[Math.min(i,g.vm.length-1)]??g.vcap,i>=k&&i<n-k?Math.max(3.2,Math.sqrt(2.3*l/Math.max(1e-3,t))):99)}for(let i=n-2;i>=0;i--)v[i]=Math.min(v[i],Math.sqrt(v[i+1]**2+2*1.9*g.ds));g.v=v}
const vAt=(g,s)=>g.v[Math.min(g.v.length-1,Math.max(0,Math.round(s/g.ds)))];
function near2(a,b,d){for(const p of a.p)for(const q of b.p)if((p[0]-q[0])**2+(p[1]-q[1])**2<d*d)return true;return false}
// who has to stop where there is no signal: the smaller road; at equal four-ways everyone; at equal T junctions the stem
function rules(n){const L=n.legs;for(const l of L)l.stop=false;if(L.length<3||n.sig>=0)return;const m=Math.min(...L.map(l=>l.cls)),M=L.filter(l=>l.cls==m);if(M.length<L.length&&M.length>1){for(const l of L)l.stop=l.cls>m;return}
  if(L.length>=4){for(const l of L)l.stop=true;return}let best=null,b=-1;for(let i=0;i<L.length;i++)for(let j=0;j<i;j++){const a=Math.abs(turn(L[i].h-L[j].h));if(a>b){b=a;best=[L[i],L[j]]}}for(const l of L)l.stop=!best.includes(l)}
const kerb=(g,i)=>g.w.at(i)/2-g.of.at(i); // lane centre to the right hand curb
// where stop signs belong, for the street module. yaw is the driver's heading.
export function stopSigns(){const o=[];for(const n of network().nodes)for(const l of n.legs)if(l.stop&&l.in){const g=l.in,t=dirAt(g,g.L),p=g.p.at(-1),k=kerb(g,-1)+.75;o.push({x:p[0]-t[1]*k+t[0]*.6,z:p[1]+t[0]*k+t[1]*.6,yaw:Math.atan2(-t[0],-t[1]),road:g.road})}return o}
// ---- railroad crossings -------------------------------------------------------------------------
// the running line, west to east, as one path; the other rail pieces are a quiet branch
export function mainLine(){const R=D.rail,K=(a,b)=>hyp(a[0]-b[0],a[1]-b[1])<1.5;let P=[...R[12]];const used=new Set([12]);for(let go=true;go;){go=false;let best=null,ba=9;R.forEach((r,i)=>{if(used.has(i))return;for(const q of[r,[...r].reverse()])if(K(q[0],P.at(-1))){const a=P.at(-2),b=P.at(-1),c=q[1],t=Math.abs(turn(Math.atan2(c[0]-b[0],c[1]-b[1])-Math.atan2(b[0]-a[0],b[1]-a[1])));if(t<ba){ba=t;best=[q,i]}}});if(best){P.push(...best[0].slice(1));used.add(best[1]);go=true}}return{p:P,used}}
export function railXings(){const {p,used}=mainLine(),branch=D.rail.filter((_,i)=>!used.has(i)),X=[];for(const r of D.roads)for(let i=1;i<r.p.length;i++)for(let j=1;j<p.length;j++){const a=r.p[i-1],b=r.p[i],c=p[j-1],d=p[j],ux=b[0]-a[0],uz=b[1]-a[1],vx=d[0]-c[0],vz=d[1]-c[1],q=ux*vz-uz*vx;if(Math.abs(q)<1e-9)continue;const t=((c[0]-a[0])*vz-(c[1]-a[1])*vx)/q,u=((c[0]-a[0])*uz-(c[1]-a[1])*ux)/q;if(t<-.02||t>1.02||u<0||u>1)continue;const x=a[0]+ux*t,z=a[1]+uz*t;if(x<BOUNDS.x0||x>BOUNDS.x1||z<BOUNDS.z0||z>BOUNDS.z1)continue;const l=hyp(ux,uz),o=X.find(o=>hyp(o.x-x,o.z-z)<9);if(!o)X.push({i:X.length,x,z,w:r.w,road:r,t:[ux/l,uz/l],closed:false});else if(r.w>o.w)o.w=r.w}
  return{main:p,branch,X}}
export const lineD=(x,z,P)=>{let d=1e9;for(let i=1;i<P.length;i++)d=Math.min(d,segDist(x,z,P[i-1],P[i]));return d};
// stretches of a path that are on or beside a track: {a,b,x} (x = the crossing, null on the quiet branch)
function zones(g,R){const o=[];let c=null;for(let i=0;i<g.p.length;i++){const [x,z]=g.p[i],m=lineD(x,z,R.main);let b=9;if(m>=4)for(const q of R.branch)b=Math.min(b,lineD(x,z,q));if(Math.min(m,b)<4){if(!c)o.push(c={a:i*g.ds,b:0,x:m<4?R.X.reduce((a,q)=>hyp(q.x-x,q.z-z)<hyp(a.x-x,a.z-z)?q:a):null});c.b=i*g.ds}else c=null}return o}
// ---- cars ----------------------------------------------------------------------------------------
const BR=2.7,GAP=2.2,MIX=['sedan','sedan','suv','suv','suv','hatch','pickup','pickup','minivan','minivan','truck','sedan'];
export class Traffic{
  constructor({signal=null,seed=5,stops=null}={}){this.N=network();this.R=rng(seed);this.cars=[];this.t=0;this.target=30;this.id=0;this.signal=signal;this.first=true;this.fx=0;this.fz=0;this.makeRoute(stops)}
  // colour for a car coming from direction h. Own signal clock when the clutter module gives none.
  light(n,h){let s=null;try{s=this.signal?.(n.sig)}catch{}if(!s){const c=(this.t+n.sig*11)%56,f=a=>c>=a&&c<a+22?'g':c>=a+22&&c<a+26?'y':'r';s={ns:f(0),ew:f(28)}}return Math.abs(h[1])>Math.abs(h[0])?s.ns:s.ew}
  // bus loop: Depot Town, over the river, up to campus and the Water Tower, back along Michigan Avenue
  makeRoute(stops){const N=this.N,W=[[30,12],[-240,22],[-700,34],[-1040,39],[-900,250],[-625,360],[-440,561],[-40,556],[111,420],[111,150],[30,12]],ok=g=>g.cls<=3&&g.from.legs.length>1&&g.to.legs.length>1;
    const near=(x,z)=>{let b=null,d=1e9;for(const g of N.lanes)if(ok(g))for(let i=0;i<g.p.length;i+=3){const q=hyp(g.p[i][0]-x,g.p[i][1]-z);if(q<d-.01){d=q;b=g}}return b},twin=g=>N.lanes.find(o=>o!==g&&o.e===g.e);
    const path=(from,T)=>{const dist=new Map([[from,0]]),prev=new Map(),Q=[from],done=new Set();while(Q.length){Q.sort((a,b)=>dist.get(a)-dist.get(b));const g=Q.shift();if(T.includes(g)&&(g!==from||done.has(from))){const o=[g];let q=prev.get(g);while(q&&q!==from){o.unshift(q);q=prev.get(q)}return o}done.add(g);for(const c of g.out){if(!ok(c.b)||c.b===twin(g))continue;const d=dist.get(g)+c.L+c.b.L*(1+c.b.cls*.1)+(Math.abs(c.ang)>.6?25:0);if(c.b===from&&T.includes(from)){dist.set(from,d);prev.set(from,g);Q.push(from)}else if(d<(dist.get(c.b)??1e9)){dist.set(c.b,d);prev.set(c.b,g);if(!Q.includes(c.b))Q.push(c.b)}}}return null};
    let start=near(...W[0]);if(dirAt(start,start.L/2)[0]>0)start=twin(start);let cur=start;const R=[start];
    for(const w of W.slice(1)){const last=w===W.at(-1),g=near(...w),T=last?[start]:[g,twin(g)];if(T.includes(cur)&&!last)continue;const p=path(cur,T);if(!p)continue;R.push(...p);cur=p.at(-1)}
    if(R.at(-1)===start)R.pop();this.route=R;this.routeL=R.reduce((a,g)=>a+g.L,0);
    // stops: the street module's stops where they lie on the right side of the route, otherwise our own
    const S=[],free=(g,s)=>s>14&&s<g.L-9&&!g.zones.some(z=>s>z.a-14&&s<z.b+15),put=(k,s,x,z,name,own)=>{if(!S.some(o=>hyp(o.x-x,o.z-z)<90)){const t=dirAt(R[k],s);S.push({k,s,x,z,name,own,g:R[k],yaw:Math.atan2(-t[0],-t[1])})}};
    for(const b of stops??[]){let best=null,d=9;R.forEach((g,k)=>{for(let i=0;i<g.p.length;i++){const t=dirAt(g,i*g.ds),dx=b.x-g.p[i][0],dz=b.z-g.p[i][1],side=-dx*t[1]+dz*t[0],q=hyp(dx,dz);if(side>0&&q<d&&free(g,i*g.ds+5)){d=q;best=[k,i*g.ds+5]}}});if(best)put(best[0],best[1],b.x,b.z,'',false)}
    const want=[['Depot Town',30,12],['Huron Street',-230,22],['Cross and Hamilton',-600,32],['Campus',-930,37],['Water Tower',-1150,41],['Washtenaw',-840,262],['Hamilton Street',-625,440],['Downtown',-440,561],['Michigan and Huron',-215,559],['River Street',112,420],['Mill Works',111,150]];
    for(const [n,x,z]of want){const h=S.find(o=>hyp(o.x-x,o.z-z)<110);if(h){h.name||=n;continue}let best=null,d=1e9;R.forEach((g,k)=>{for(let i=0;i<g.p.length;i+=2)if(free(g,i*g.ds)){const q=hyp(g.p[i][0]-x,g.p[i][1]-z);if(q<d){d=q;best=[k,i*g.ds]}}});if(best&&d<90){const g=R[best[0]],s=best[1]-5,p=posAt(g,s),t=dirAt(g,s),o=kerb(g,Math.round(s/g.ds))+1.1;put(best[0],best[1],p[0]-t[1]*o,p[1]+t[0]*o,n,true)}}
    for(const s of S)s.name||=s.g.n??'Bus stop';S.sort((a,b)=>a.k-b.k||a.s-b.s);this.stops=S}
  addBuses(n=2){for(let i=0;i<n;i++){const S=this.stops[Math.floor(i*this.stops.length/n)],c=this.make('bus',S.g,S.s-.05,{k:S.k,stop:null,hold:0,done:null,doors:0,at:null});this.cars.push(c)}}
  busNext(b){const R=this.route;return R[b.k].out.find(o=>o.b===R[(b.k+1)%R.length])}
  make(type,g,s,bus=null){const sp=SPEC[type],R=this.R,c={id:this.id++,type,sp,g,s,bus,v:0,a:0,prev:[],next:null,col:Math.floor(R()*64),tint:R(),x:0,y:0,z:0,yaw:0,pitch:0,spin:0,steer:0,brake:0,blink:0,still:0,honk:0,anger:0,arr:0,agg:.86+R()*.24,occ:[]};c.next=this.choose(c,g);
    let need=sp.L+3-s,q=g;while(need>0){const o=q.kind=='lane'?q.in[0]:q.a;if(!o)break;c.prev.push(o);need-=o.L;q=o}this.place(c,1);return c}
  choose(c,g){if(c.bus)return this.busNext(c.bus);const o=g.out;if(!o.length)return null;const w=o.map(q=>(Math.abs(q.ang)<.5?3:1)*(5.4-q.b.cls)*(c.type=='truck'&&q.b.cls>3?.05:1));let t=w.reduce((a,b)=>a+b,0)*this.R();for(let i=0;i<o.length;i++)if((t-=w[i])<=0)return o[i];return o.at(-1)}
  // a point s metres along this car's own path; negative s reaches back onto the paths behind it
  at(c,s){const g=c.g;if(s>=0)return posAt(g,s);for(const q of c.prev){s+=q.L;if(s>=0)return posAt(q,s)}const q=c.prev.at(-1)??g,p=q.p[0],t=dirAt(q,0);return[p[0]+t[0]*s,p[1]+t[1]*s]}
  // both axles sit on the path, which gives natural turning
  place(c,snap){const sp=c.sp,h=sp.L/2,sf=c.s-(h-sp.wf),f=this.at(c,sf),r=this.at(c,c.s-(h-sp.wr)),l=hyp(f[0]-r[0],f[1]-r[1])||1,tx=(f[0]-r[0])/l,tz=(f[1]-r[1])/l,b=sp.wf-sp.wr;c.x=r[0]-tx*sp.wr;c.z=r[1]-tz*sp.wr;if(c.dodge){c.x-=tz*c.dodge;c.z+=tx*c.dodge}c.tx=tx;c.tz=tz;c.yaw=Math.atan2(-tx,-tz);
    const n=this.at(c,Math.min(c.g.L,sf+1.5)),e=hyp(n[0]-f[0],n[1]-f[1]);c.steer+=((e>.3?Math.max(-.6,Math.min(.6,1.6*turn(Math.atan2(f[0]-n[0],f[1]-n[1])-c.yaw))):0)-c.steer)*.25;
    if(hyp(c.x-this.fx,c.z-this.fz)<330){const yf=floorAt(f[0],f[1],60),yr=floorAt(r[0],r[1],60),k=snap||c.yf===undefined?1:.35;c.yf=(c.yf??0)+(yf-(c.yf??0))*k;c.yr=(c.yr??0)+(yr-(c.yr??0))*k;c.y=c.yr+(c.yf-c.yr)*(-sp.wr)/b;c.pitch=Math.atan2(c.yf-c.yr,b)}else c.yf=c.yr=undefined}
  // note every stretch of path that each car's body covers
  occupy(){const seen=this.seen??=[];for(const g of seen)g.occ.length=0;seen.length=0;for(const c of this.cars){c.occ.length=0;let t=c.s-c.sp.L,g=c.g,f=c.s,i=0;for(;;){if(!g.occ.length)seen.push(g);g.occ.push({c,tail:t,front:f});c.occ.push(g);if(t>=0||i>=c.prev.length)break;g=c.prev[i++];f=g.L;t+=g.L}}}
  // free length from the start of a lane to the last car on it, minus cars already on their way in
  room(g,me){let m=g.L+(g.out.length?0:99);for(const o of g.occ)if(o.c!==me)m=Math.min(m,Math.max(0,o.tail));for(const [o,k]of g.from.res)if(o!==me&&k.b===g&&!o.occ.includes(g))m-=o.sp.L+GAP;return m-GAP}
  // crossings this car would touch between its stopping place and the far side of the junction, and the room it needs there
  need(c,k){const len=c.sp.L;let r=len+1;const zs=[...k.zones];for(const z of k.b.zones)if(z.a<r+2){r=z.b+len+1.2;zs.push(z)}for(const z of c.g.zones)if(c.g.L-z.b<len+3)zs.push(z);return[r,zs.some(z=>z.x?.closed)]}
  // may this car take its way k through the junction now?
  clear(c,k,stopped){const n=k.node,[need,shut]=this.need(c,k),mine=this.state(c.g,k);if(shut||mine=='r')return false;if(k.b.L<need+GAP+.3?k.b.occ.some(o=>o.c!==c)||[...n.res].some(([o,q])=>o!==c&&q.b===k.b):this.room(k.b,c)<need)return false;for(const [o,q]of n.res)if(o!==c&&q!==k&&k.hit.has(q))return false;
    // give way to traffic that does not have to stop, and to whoever was here first
    for(const l of n.legs){const g=l.in;if(!g||g===c.g)continue;const st=this.state(g,null);for(const o of g.occ){const q=o.c;if(q.g!==g||!q.next||!k.hit.has(q.next)||n.res.has(q))continue;const d=g.L-q.s,left=k.ang>.4,ql=q.next.ang>.4;if(st=='free'&&(mine!='free'||(left&&!ql))&&q.v>.6&&d<q.v*4.2+3)return false;if(stopped&&q.arr&&q.arr<c.arr-.01&&st!='r'&&this.t-q.arr<12)return false}}return true}
  // what the approach allows for this move: free (green or main road), stop (sign, or right on red), y, r
  state(g,k){const n=g.to;if(n.sig>=0){const s=this.light(n,dirAt(g,g.L));return s=='g'?'free':s=='y'?(k?'y':'free'):k&&k.ang<-.7?'stop':'r'}return g.leg.stop?'stop':'free'}
  // obst: people and other things to stop for, [{x,z,r,me,car}]
  step(dt,fx,fz,obst=[]){this.t+=dt;this.fx=fx;this.fz=fz;this.occupy();const drop=[];
    for(const c of this.cars){const len=c.sp.L,g=c.g,nx=c.next,v2=c.v*c.v,lane=g.kind=='lane';let lim=vAt(g,c.s)*c.agg,hold=1e9;const stop=d=>{hold=Math.min(hold,d)};
      const ahead=lane?nx:g.b;if(ahead)lim=Math.min(lim,Math.sqrt(vAt(ahead,0)**2+2*1.8*Math.max(0,g.L-c.s)));
      // the vehicle in front, on this and the next paths
      let base=-c.s,lead=1e9,lv=0;for(const q of lane?[g,nx,nx?.b]:[g,g.b]){if(!q)break;for(const o of q.occ){if(o.c===c||(q===g&&(o.front<c.s||(o.front==c.s&&o.c.id>c.id))))continue;const d=base+o.tail;if(d<lead){lead=d;lv=o.c.v}}base+=q.L;if(base>90||lead<1e8)break}
      if(lead<1e8){const d=lead-GAP-.4;lim=d<=.02?0:Math.min(lim,Math.sqrt(lv*lv*.8+2*BR*.7*Math.max(0,d-lv*.75)))}
      if(lane){
        // tracks in the middle of a block: go only when the far side has room for the whole car
        for(const z of g.zones){const d=z.a-1.2-c.s;if(g.L-z.b<len+3||d<-.6||d>v2/4.4+8)continue;let m=1e9;for(const o of g.occ)if(o.c!==c&&o.front>c.s)m=Math.min(m,o.tail);if((z.x?.closed||m<z.b+len+1.5)&&d>v2/11-.7)stop(d)}
        // the end of the block (moved back when tracks lie just before it)
        if(nx){const n=nx.node;let end=g.L;for(const z of g.zones)if(g.L-z.b<len+3)end=Math.min(end,z.a-1.2);const d=end-c.s;
          if(d>-.5){const st=this.state(g,nx);
            if(n.res.has(c)){if((st=='r'||st=='y'||this.need(c,nx)[1])&&d>v2/7.2+.3)n.res.delete(c)}
            else if(d<v2/4.2+c.v*.6+3){if(d<2.2&&c.v<.35&&!c.arr)c.arr=this.t;const halted=!!c.arr&&this.t-c.arr>.9;
              if(st=='free'?this.clear(c,nx,halted):st=='stop'?halted&&this.clear(c,nx,true):st=='y'?(d<v2/6||(halted&&this.t-c.arr>4))&&this.clear(c,nx,halted):false)n.res.set(c,nx);
              else if(halted&&!c.bus&&this.t-c.arr>18&&g.out.length>1&&st!='r'){c.next=this.choose(c,g);c.arr=this.t-1}}
            if(!n.res.has(c))stop(d)}
          else if(!n.res.has(c))n.res.set(c,nx)}
        // buses: pull up, open the doors, wait, go
        if(c.bus){const b=c.bus;b.stop=null;for(const S of this.stops)if(S.k===b.k&&S!==b.done&&S.s>c.s-1){b.stop=S;const d=S.s-c.s;if(d<60){stop(Math.max(0,d));if(d<.9&&c.v<.25){b.hold+=dt;b.at=S;b.doors=Math.min(1,b.doors+dt*.9);if(b.hold>(b.long?17:11)){b.done=S;b.hold=0;b.long=false;b.stop=null}}}break}
          if(!b.hold&&b.doors>0){b.doors=Math.max(0,b.doors-dt*.9);stop(0);if(!b.doors)b.at=null}}}
      // people and other things in the way. A car already on the tracks clears them first.
      let who=null,side=0;c.pass=Math.max(0,(c.pass??0)-dt);const onTrack=g.zones.some(z=>c.s>z.a&&c.s-len<z.b);
      for(const o of obst){const dx=o.x-c.x,dz=o.z-c.z,f=dx*c.tx+dz*c.tz;if(f<0||f>34||dx*dx+dz*dz>1200)continue;let near=1e9,at=0;for(let q=0;q<=30;q+=1.6){let s=c.s+q,p;if(s<=g.L)p=posAt(g,s);else{s-=g.L;if(!ahead||s>ahead.L)break;p=posAt(ahead,s)}const e=hyp(o.x-p[0],o.z-p[1]);if(e<near){near=e;at=q}}
        if(near<c.sp.W/2+o.r+(o.car?.12:.38)&&f-len/2>-1.2){const d=Math.max(0,at-o.r-(o.car?1.9:2.4));
          // somebody who just stands there at the edge of the road: wait a moment, then ease round them
          if(!o.me&&!o.car&&o.still>5){if(c.v<.3&&d<2&&(c.pw=(c.pw??0)+dt)>3){c.pass=5;c.pw=0}if(c.pass>0){lim=Math.min(lim,2.4);if(d<7||f<len/2+2)side=(-dx*c.tz+dz*c.tx+(c.dodge??0)>0?-1:1)*Math.min(1,c.sp.W/2+o.r+.45-near);if(d<7)c.pass=5;continue}}
          if(!onTrack||o.me){if(d<hold)who=o;stop(d)}}}
      c.dodge=(c.dodge??0)+Math.max(-.8*dt,Math.min(.8*dt,side-(c.dodge??0)))*(c.v>.15?1:0);
      if(hold<1e8){const h=Math.max(0,hold-.12);lim=Math.min(lim,Math.sqrt(2*BR*h),h/Math.max(dt,.05))}
      const v0=c.v,up=c.type=='bus'||c.type=='truck'?1.15:1.9,a=lim>c.v?Math.min(up*(1-.45*c.v/14),(lim-c.v)/.35):Math.max(-7.5,(lim-c.v)/Math.max(dt,.18));c.v=Math.max(0,c.v+a*dt);if(c.v<.03&&lim<.05)c.v=0;
      let mv=c.v*dt;if(lead<1e8)mv=Math.min(mv,Math.max(0,lead-1.2));if(hold<1e8)mv=Math.min(mv,Math.max(0,hold));c.s+=mv;c.a+=((c.v-v0)/dt-c.a)*Math.min(1,dt*6);c.brake=c.a<-.7||c.v<.2?1:0;c.spin+=mv/c.sp.r;c.still=c.v<.1?c.still+dt:0;c.hold=hold;c.lead=lead;c.who=who;
      if(who?.me&&c.v<.3){c.anger+=dt;if(c.anger>3.2){c.honk=1;c.anger=-6}}else c.anger=0;
      const tn=lane?(nx&&g.L-c.s<38?nx:null):g;c.blink=c.bus?.at?1:tn&&Math.abs(tn.ang)>.55?(tn.ang>0?-1:1):0;
      // on to the next path
      while(c.s>c.g.L){const o=c.g;if(o.kind=='lane'){if(!c.next){drop.push(c);break}c.s-=o.L;c.prev.unshift(o);c.g=c.next;c.g.node.res.set(c,c.g);c.arr=0;c.next=null}else{c.s-=o.L;c.prev.unshift(o);c.g=o.b;if(c.bus){c.bus.k=(c.bus.k+1)%this.route.length;c.bus.done=null}c.next=this.choose(c,c.g)}let L=0,i=0;while(i<c.prev.length&&L<len+4)L+=c.prev[i++].L;c.prev.length=i}
      this.place(c)}
    if(drop.length)this.cars=this.cars.filter(c=>!drop.includes(c));
    // a junction is released once the car's tail is clear of it
    this.occupy();const live=new Set(this.cars);for(const n of this.N.nodes)for(const [c,k]of n.res)if(!live.has(c)||(c.g!==k.a&&!c.occ.includes(k)))n.res.delete(c);this.populate(fx,fz,obst)}
  remove(c){this.cars=this.cars.filter(o=>o!==c);for(const n of this.N.nodes)n.res.delete(c)}
  // keep the streets round the player busy; cars come and go out of sight
  populate(fx,fz,obst){const jump=hyp(fx-(this.lx??1e9),fz-(this.lz??1e9))>120;this.lx=fx;this.lz=fz;if(jump){for(const c of[...this.cars])if(!c.bus&&hyp(c.x-fx,c.z-fz)>380)this.remove(c);this.first=true}
    let n=0;for(const c of[...this.cars]){const d=hyp(c.x-fx,c.z-fz);if(!c.bus&&(d>430||(c.still>70&&d>130)))this.remove(c);else if(d<400)n++}
    if(!this.near||hyp(fx-this.nx,fz-this.nz)>40){this.nx=fx;this.nz=fz;this.near=[];for(const g of this.N.lanes)for(let s=9;s<g.L-12;s+=9){const p=posAt(g,s),d=hyp(p[0]-fx,p[1]-fz);if(d<390)this.near.push({g,s,d,w:[0,5,3,2,.55,.2][g.cls]})}}
    const miss=this.target-n,all=this.first;this.first=false;if(!this.near.length)return;
    for(let k=0,tries=0;k<(all?miss:Math.min(1,miss))&&tries<(all?600:5);tries++){const q=this.near[Math.floor(this.R()*this.near.length)];if(q.d<(all?26:215)||this.R()*5>q.w)continue;const s=q.s+this.R()*3;let type=MIX[Math.floor(this.R()*MIX.length)];if(type=='truck'&&q.g.cls>3)type='sedan';const len=SPEC[type].L;if(s-len<2||q.g.L-s<16||q.g.zones.some(z=>s>z.a-9&&s-len<z.b+3)||q.g.occ.some(o=>o.front>s-len-16&&o.tail<s+22))continue;
      const p=posAt(q.g,s-len/2);if(obst.some(o=>hyp(o.x-p[0],o.z-p[1])<9))continue;const c=this.make(type,q.g,s);c.v=vAt(q.g,s)*.8;this.cars.push(c);if(!q.g.occ.length)this.seen.push(q.g);q.g.occ.push({c,tail:s-len,front:s});k++}}
}
