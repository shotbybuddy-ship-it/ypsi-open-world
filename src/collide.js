// Everything solid. Polygons (walls, any shape) and circles (posts, trunks), stored in a grid.
const CS=10,grid=new Map(); const put=(o,x0,z0,x1,z1)=>{o.cells=[];for(let i=Math.floor(x0/CS);i<=Math.floor(x1/CS);i++)for(let j=Math.floor(z0/CS);j<=Math.floor(z1/CS);j++){const k=i+','+j,a=grid.get(k);a?a.push(o):grid.set(k,[o]);o.cells.push(k)}return o};
export const addPoly=(p,y0=-99,y1=99)=>{const xs=p.map(q=>q[0]),zs=p.map(q=>q[1]);return put({p,y0,y1},Math.min(...xs)-1,Math.min(...zs)-1,Math.max(...xs)+1,Math.max(...zs)+1)};
export const addCircle=(x,z,r,y0=-99,y1=99)=>put({x,z,r,y0,y1},x-r-1,z-r-1,x+r+1,z+r+1);
export const remove=o=>{for(const k of o.cells){const a=grid.get(k),i=a?.indexOf(o)??-1;if(i>=0)a.splice(i,1)}};
export const near=(x,z)=>grid.get(Math.floor(x/CS)+','+Math.floor(z/CS))??[];
// push a circle of radius r at (x,z) out of anything solid. y is the feet height.
export function solve(x,z,r=.32,y=0,skip=null){for(let it=0;it<4;it++){let moved=false;for(const o of near(x,z)){if(o===skip||y>o.y1||y+1.7<o.y0)continue;if(!o.p){const dx=x-o.x,dz=z-o.z,d=Math.hypot(dx,dz)||.001,q=r+o.r;if(d<q-1e-4){x=o.x+dx/d*q;z=o.z+dz/d*q;moved=true}continue}
  let bd=1e9,bx=0,bz=0,ins=false;const P=o.p;for(let i=0,j=P.length-1;i<P.length;j=i++){const a=P[j],b=P[i];if((b[1]>z)!==(a[1]>z)&&x<(a[0]-b[0])*(z-b[1])/(a[1]-b[1])+b[0])ins=!ins;const dx=b[0]-a[0],dz=b[1]-a[1],t=Math.min(1,Math.max(0,((x-a[0])*dx+(z-a[1])*dz)/(dx*dx+dz*dz||1))),px=a[0]+dx*t,pz=a[1]+dz*t,d=Math.hypot(x-px,z-pz);if(d<bd){bd=d;bx=px;bz=pz}}
  if(ins||bd<r-1e-4){const s=ins?-1:1,d=bd||.001,k=ins?r+bd:r-bd;x+=s*(x-bx)/d*k;z+=s*(z-bz)/d*k;moved=true}}if(!moved)break}return[x,z]}
export function blocked(x,z,r=.3,y=0){const [a,b]=solve(x,z,r,y);return Math.hypot(a-x,b-z)>.02}
