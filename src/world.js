// The real map, shared by every part of the world. x = east, y = up, z = south, metres. Origin: 29 E Cross St.
// Data comes from data/world.json, data/ground.png and data/height.png (made by tools/prep_map.py from public SEMCOG layers).
export const D={}; export const BOUNDS={x0:0,z0:0,x1:0,z1:0}; export const WATER_Y=-6; export const TOWER=[-1206,57]; export const DECKS=[];
let G,GW,GH,HH,HW,HN; const CELL=24, roadGrid=new Map(), bGrid=new Map();
export const C={YARD:0,ROAD:1,WALK:2,BUILDING:3,LOT:4,PARK:5,WATER:6,BALLAST:7,PATH:8,BANK:9,CROSSWALK:10};
async function pixels(url){const b=await (await fetch(url)).blob(),i=await createImageBitmap(b,{colorSpaceConversion:'none',premultiplyAlpha:'none'}),c=document.createElement('canvas');c.width=i.width;c.height=i.height;const g=c.getContext('2d',{willReadFrequently:true});g.drawImage(i,0,0);return g.getImageData(0,0,i.width,i.height)}
const key=(x,z)=>Math.floor(x/CELL)+','+Math.floor(z/CELL), add=(m,k,o)=>{const a=m.get(k);a?a.includes(o)||a.push(o):m.set(k,[o])};
export async function loadWorld(){
  Object.assign(D,await (await fetch('data/world.json')).json());[BOUNDS.x0,BOUNDS.z0,BOUNDS.x1,BOUNDS.z1]=D.bounds;
  const g=await pixels('data/ground.png');GW=g.width;GH=g.height;G=new Uint8Array(GW*GH);for(let i=0;i<G.length;i++)G[i]=g.data[i*4];
  const h=await pixels('data/height.png');HW=h.width;HN=h.height;HH=new Float32Array(HW*HN);for(let i=0;i<HH.length;i++)HH[i]=(h.data[i*4]*256+h.data[i*4+1])/65535*48-12;
  for(const r of D.roads)for(let i=0;i<r.p.length-1;i++){const a=r.p[i],b=r.p[i+1],n=Math.ceil(Math.hypot(b[0]-a[0],b[1]-a[1])/8)+1;for(let k=0;k<=n;k++){const x=a[0]+(b[0]-a[0])*k/n,z=a[1]+(b[1]-a[1])*k/n;for(let u=-1;u<2;u++)for(let v=-1;v<2;v++)add(roadGrid,key(x+u*CELL,z+v*CELL),r)}}
  for(const b of D.buildings){const xs=b.p.map(p=>p[0]),zs=b.p.map(p=>p[1]);b.box=[Math.min(...xs),Math.min(...zs),Math.max(...xs),Math.max(...zs)];b.y=Math.min(...b.p.map(p=>height(...p)));for(let x=b.box[0]-CELL;x<=b.box[2]+CELL;x+=CELL)for(let z=b.box[1]-CELL;z<=b.box[3]+CELL;z+=CELL)add(bGrid,key(x,z),b)}
  for(const b of D.bridges)DECKS.push(b);
  for(const s of STORIES)s.at=openSpot(...s.near);for(const l of LANTERNS)l.at=openSpot(...l.near)}
export const surf={cls:null,lift:null}; // ground.js fills these with exact half-metre surfaces: (x,z)=>class and (x,z)=>metres above height()
export const ground=(x,z)=>{if(surf.cls)return surf.cls(x,z);const i=Math.floor(x-BOUNDS.x0),j=Math.floor(z-BOUNDS.z0);return i<0||j<0||i>=GW||j>=GH?0:G[j*GW+i]};
export function height(x,z){const u=Math.min(HW-1.001,Math.max(0,(x-BOUNDS.x0)/2-.5)),v=Math.min(HN-1.001,Math.max(0,(z-BOUNDS.z0)/2-.5)),i=u|0,j=v|0,f=u-i,g=v-j,k=j*HW+i;return(HH[k]*(1-f)+HH[k+1]*f)*(1-g)+(HH[k+HW]*(1-f)+HH[k+HW+1]*f)*g}
// bridge decks: {k:'road'|'rail'|'foot',a,b,w,ya,yb}. Height along the deck, or null when off it.
export function deckY(d,x,z,pad=0){const dx=d.b[0]-d.a[0],dz=d.b[1]-d.a[1],L=Math.hypot(dx,dz),t=((x-d.a[0])*dx+(z-d.a[1])*dz)/L,s=Math.abs((x-d.a[0])*dz-(z-d.a[1])*dx)/L;return t<-pad||t>L+pad||s>d.w/2+pad?null:d.ya+(d.yb-d.ya)*Math.min(1,Math.max(0,t/L))}
// raised surfaces above the terrain: sidewalks and curbs. ground.js draws them at exactly this offset.
export const LIFT={0:0,1:.02,2:.15,3:0,4:.03,5:0,6:0,7:.10,8:.05,9:0,10:.02};
export const surfaceY=(x,z)=>height(x,z)+(surf.lift?surf.lift(x,z):LIFT[ground(x,z)]??0);
export function floorAt(x,z,y=99){let h=surfaceY(x,z);for(const d of DECKS){const q=deckY(d,x,z);if(q!==null&&q<=y+.8&&q>h)h=q}return h}
export const segDist=(x,z,a,b)=>{const dx=b[0]-a[0],dz=b[1]-a[1],t=Math.min(1,Math.max(0,((x-a[0])*dx+(z-a[1])*dz)/(dx*dx+dz*dz||1)));return Math.hypot(x-a[0]-dx*t,z-a[1]-dz*t)};
export const lineDist=(x,z,P)=>{let d=1e9;for(let i=0;i<P.length-1;i++)d=Math.min(d,segDist(x,z,P[i],P[i+1]));return d};
export const roadsNear=(x,z)=>roadGrid.get(key(x,z))??[]; export const buildingsNear=(x,z)=>bGrid.get(key(x,z))??[];
export function nearestRoad(x,z,ok=()=>true){let b=null,d=1e9;for(const r of roadsNear(x,z)){if(!ok(r))continue;const q=lineDist(x,z,r.p);if(q<d){d=q;b=r}}return b&&{road:b,d}}
export const railDist=(x,z)=>{let d=1e9;for(const p of D.rail)d=Math.min(d,lineDist(x,z,p));return d};
export const inPoly=(x,z,p)=>{let c=false;for(let i=0,j=p.length-1;i<p.length;j=i++)if((p[i][1]>z)!==(p[j][1]>z)&&x<(p[j][0]-p[i][0])*(z-p[i][1])/(p[j][1]-p[i][1])+p[i][0])c=!c;return c};
export const byAddress=a=>D.buildings.find(b=>b.a===a);
// nearest place a person can stand, clear of walls
export function openSpot(x,z){for(let r=0;r<40;r+=.7)for(let k=0;k<Math.max(1,r*5);k++){const a=k/Math.max(1,r*5)*6.283,X=x+r*Math.cos(a),Z=z+r*Math.sin(a);let ok=true;for(let u=-1.6;u<=1.6&&ok;u+=.8)for(let v=-1.6;v<=1.6;v+=.8){const g=ground(X+u,Z+v);if(g==3||g==6||g==1||g==7){ok=false;break}}if(ok)return[X,Z]}return[x,z]}
const pretty=n=>n.replace(/^(.*) (St|Ave) ([NSEW])$/,'$3 $1 $2');
export function whereAmI(x,z){let place='';for(const [n,a,b,r] of PLACES)if(Math.hypot(a-x,b-z)<r){place=n;break}const q=nearestRoad(x,z,r=>r.n),street=q&&q.d<45?pretty(q.road.n):'';return{place,street}}
export const ss=(a,b,x)=>{const t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t)};
export const hash=(x,z=0)=>{const s=Math.sin(x*127.1+z*311.7)*43758.5453;return s-Math.floor(s)};
export function rng(s){return()=>{s|=0;s=s+0x6D2B79F5|0;let t=Math.imul(s^s>>>15,1|s);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296}}
export const PLACES=[['The Water Tower',-1206,57,55],['The Tridge',-140,18,24],['Freighthouse',-18,-75,34],['The Depot',47,-61,24],['Depot Town',25,5,95],['Frog Island Park',-130,-150,105],['Riverside Park',-150,260,135],['Downtown Ypsilanti',-330,560,150],['Eastern Michigan University',-1080,-250,300]];
export const STORIES=[
 {id:'thompson',t:'Thompson Block',near:[118,2],s:'Mark Norris put this up around 1861, reusing bricks from his old Western Hotel across the street. It was meant for shops and homes, but the Civil War got there first, and Union soldiers used it as a barracks in 1862. A fire gutted it in September 2009. It has since been rebuilt, with lofts upstairs.'},
 {id:'depot',t:'Michigan Central Depot',near:[62,-50],s:'The first train reached Ypsilanti in 1838, and the neighborhood took its name from the stop. This depot followed in the 1860s, three stories tall and said to be the finest between Detroit and Chicago. A fire in 1910 left it with a single story.'},
 {id:'freight',t:'The Freighthouse',near:[-34,-72],s:'For about a century, goods coming through Ypsilanti were loaded and unloaded here. It went up in the late 1870s beside the Michigan Central tracks. The city bought it in 1979, closed it in 2004, and brought it back after a 2016 rehab.'},
 {id:'sidetrack',t:'Masonic Block and Sidetrack',near:[80,22],s:'The three eastern bays date to 1854, and the story goes that they were built to welcome President Franklin Pierce. Look at the clipped corner: a train jumped the tracks in 1929 and took part of the building with it. The front door moved to Cross Street two years later.'},
 {id:'follett',t:'Follett House',near:[-38,4],s:'Banker Benjamin Follett backed this hotel in the 1850s, when trains full of travelers were stopping down the block. It had shops at street level, rooms above them, and a ballroom upstairs.'},
 {id:'museum',t:'Automotive Heritage Museum',near:[128,20],s:'This corner sold cars for decades, including Hudsons. The building dates to 1892, and it has been a car museum since 1995.'},
 {id:'signal',t:'Signal Tower',near:[84,0],s:'Railroad men once watched the crossing from a tower like this one. The one you see is a 1991 rebuild of the late 1800s original.'},
 {id:'mill',t:'Mill Works',near:[116,140],s:'Parts of this complex go back to 1840, which makes it some of the oldest building stock around. The Ypsilanti Machine Works made equipment for grain mills here.'},
 {id:'tridge',t:'The Tridge',near:[-120,34],s:'One footbridge, three ends. It meets in the middle under the Cross Street bridge and ties together Riverside Park, Frog Island and Depot Town.'},
 {id:'frog',t:'Frog Island',near:[-105,-60],s:'This really was an island. For about a hundred years a millrace cut it off from town and powered flour mills, sawmills and foundries. Ypsilanti High School took it over for its athletic fields in 1933.'},
 {id:'riverside',t:'Riverside Park',near:[-165,170],s:'Sixteen acres of river bottom that used to flood behind the big houses up on Huron Street. The Olmsted Brothers drew up an early plan for it. In winter, kids sled down the west slope.'},
 {id:'tower',t:'Ypsilanti Water Tower',near:[-1206,82],s:'Finished in 1890, 147 feet tall, on the highest ground in the city. The base is 85 feet and clad in Joliet limestone. Until 1956 it was the only water tower Ypsilanti had.'}];
export const LANTERNS=[['Behind the shops on Cross',[0,-34]],['Trackside at the Freighthouse',[-22,-100]],['By the depot',[70,-78]],['Under the Cross Street bridge',[-182,34]],['Far end of the Frog Island track',[-150,-225]],['Down the Riverside path',[-128,360]],['Alley off Michigan Avenue',[-330,500]],['Behind the Mill Works',[165,150]],['Pearl Street side',[-395,440]],['At the foot of the Water Tower',[-1206,28]],['Campus walk',[-1010,-160]],['River Street, south end',[112,430]]].map(([t,near])=>({t,near}));
