// Starts everything, moves the player, runs the loop. Each world part lives in its own module (see docs/CONTRACT.md).
import * as THREE from 'three'; import * as W from './world.js'; import {solve,near} from './collide.js'; import {U,M,loadTextures,makeMaterials} from './materials.js'; import {cull,loadKit} from './kit.js'; import {Atmosphere,liveWeather} from './sky.js'; import {Avatar} from './avatar.js'; import {Sound} from './audio.js'; import * as Post from './post.js'; import * as UI from './ui.js';
const $=i=>document.getElementById(i),canvas=$('v'); export const store={get(k,d){try{return JSON.parse(localStorage.getItem('ypsi2.'+k))??d}catch{return d}},set(k,v){try{localStorage.setItem('ypsi2.'+k,JSON.stringify(v))}catch{}}};
const ORDER=['ground','buildings','trees','clutter','people','vehicles']; const only=window.__only?.split(',');
// this small object is all a server would need to share for multiplayer
export const pl={x:0,y:0,z:0,yaw:0,pitch:-.02,vy:0,speed:0,face:0,air:false,view:store.get('view',3),drone:false,vehicle:null};
export const ctx={THREE,W,M,U,pl,store,mods:{},keys:new Set(),quality:2,playing:false,menu:false,colliderSolve:solve};
const {keys}=ctx; let scene,cam,renderer,atmo,me,snd,autoQ=true,camD=3.4,bob=0,stepAcc=0,safe=[0,0],last=0,slow=0,cnt=0,nf=0;
const tick=()=>new Promise(r=>setTimeout(r,0));let prog=0;const bar=v=>{prog=Math.max(prog,v);$('bar').firstElementChild.style.width=Math.round(prog*100)+'%'};
async function boot(){
  renderer=new THREE.WebGLRenderer({canvas,antialias:false,powerPreference:'high-performance'});renderer.shadowMap.enabled=true;renderer.shadowMap.type=THREE.PCFSoftShadowMap;renderer.toneMapping=THREE.ACESFilmicToneMapping;
  scene=new THREE.Scene();cam=new THREE.PerspectiveCamera(66,1,.12,4200);snd=new Sound();Object.assign(ctx,{scene,cam,renderer,snd});let n=0;
  await Promise.all([W.loadWorld().then(()=>bar(.12)),loadTextures(renderer,()=>bar(.12+.2*Math.min(1,++n/40))),loadKit('assets/kit.glb')]);bar(.34);makeMaterials(renderer);
  atmo=ctx.atmo=new Atmosphere(scene,renderer);atmo.set({hour:store.get('hour',15.6),season:store.get('season','fall'),...UI.WX[store.get('wx','partly')]});await tick();
  let i=0;for(const name of ORDER){if(!only||only.includes(name)){try{const m=await import(`./${name}.js`);const api=await m.build(ctx);ctx.mods[name]=api??{}}catch(e){console.error('module '+name+' failed: '+(e.stack||e))}}bar(.36+.58*(++i/ORDER.length));await tick()}
  me=ctx.me=await Avatar.create?.({player:true})??new Avatar({cap:true});scene.add(me.root);
  Post.init(ctx);const s=W.openSpot(...(store.get('pos',null)??[42,4]));pl.x=s[0];pl.z=s[1];pl.y=W.floorAt(...s);pl.yaw=pl.face=store.get('yaw',1.45);safe=[pl.x,pl.z];
  const q=store.get('q','auto');autoQ=q=='auto';setQ(autoQ?2:+q);resize();UI.init(ctx,{go,setQ:v=>{store.set('q',v);autoQ=v=='auto';setQ(autoQ?2:+v)},still,start,liveWeather});bar(1);
  frame(.016,0);window.__ypsi={ctx,scene,cam,renderer,atmo,pl,me,W,U,M,frame,draw,setQ,UI,go};if(!window.__manual)requestAnimationFrame(loop)}
function setQ(q){ctx.quality=q;const s=atmo.sun.shadow,n=[1536,2048,3072][q];if(s.mapSize.x!=n){s.mapSize.set(n,n);s.map?.dispose();s.map=null}atmo.setShadow([60,75,95][q]);for(const m of Object.values(ctx.mods))m.setQuality?.(q);Post.setQuality(q);resize()}
function resize(){const w=innerWidth,h=innerHeight,r=Math.min(devicePixelRatio||1,[.75,1,1.5][ctx.quality]);renderer.setPixelRatio(r);renderer.setSize(w,h,false);Post.resize(w,h,r);cam.aspect=w/h;cam.updateProjectionMatrix()}addEventListener('resize',()=>ctx.cam&&ctx.atmo&&resize());
function start(){ctx.playing=true;canvas.focus();snd.start()}
export function go(x,z,yaw){const v=ctx.mods.vehicles;if(pl.vehicle)v?.exit?.(true);[x,z]=solve(...W.openSpot(x,z));Object.assign(pl,{x,z,y:W.floorAt(x,z)+.02,air:false,speed:0,drone:false,vy:0});if(yaw!==undefined)pl.yaw=pl.face=yaw;safe=[x,z]}
const K=k=>keys.has(k); export const input=()=>({f:(K('KeyW')||K('ArrowUp')?1:0)-(K('KeyS')||K('ArrowDown')?1:0),s:(K('KeyD')||K('ArrowRight')?1:0)-(K('KeyA')||K('ArrowLeft')?1:0),run:K('ShiftLeft')||K('ShiftRight'),space:K('Space'),up:K('KeyE'),down:K('KeyQ')});ctx.input=input;
function walk(dt,i){const {f,s}=i,L=Math.hypot(f,s)||1,want=(f||s)?(i.run?6.4:2.0)*(f<0?.8:1):0;pl.speed+=(want-pl.speed)*Math.min(1,dt*8);const sy=Math.sin(pl.yaw),cy=Math.cos(pl.yaw);if(f||s){pl.dx=(-sy*f+cy*s)/L;pl.dz=(-cy*f-sy*s)/L}
  let nx=pl.x+(pl.dx??0)*pl.speed*dt,nz=pl.z+(pl.dz??0)*pl.speed*dt;[nx,nz]=solve(nx,nz,.32,pl.y);nx=Math.max(W.BOUNDS.x0+30,Math.min(W.BOUNDS.x1-30,nx));nz=Math.max(W.BOUNDS.z0+30,Math.min(W.BOUNDS.z1-30,nz));
  const ok=(x,z)=>{const h=W.floorAt(x,z,pl.y);return h>W.WATER_Y-.3&&(pl.air||(h-pl.y<.62&&pl.y-h<1))};let done=ok(nx,nz);if(done){pl.x=nx;pl.z=nz}else{const mx=nx-pl.x,mz=nz-pl.z;for(const q of [.45,-.45,.9,-.9,1.35,-1.35]){const c=Math.cos(q),n=Math.sin(q),x=pl.x+(mx*c-mz*n)*c,z=pl.z+(mx*n+mz*c)*c;if(ok(x,z)){pl.x=x;pl.z=z;done=true;break}}if(!done)pl.speed*=.4}
  const g=W.floorAt(pl.x,pl.z,pl.y);if(pl.air){pl.vy-=17*dt;pl.y+=pl.vy*dt;if(pl.y<=g){pl.y=g;pl.air=false;pl.vy=0}}else{pl.y+=(g-pl.y)*Math.min(1,dt*16);if(i.space){pl.air=true;pl.vy=5.2}}
  if(W.height(pl.x,pl.z)<W.WATER_Y-.2&&pl.y<W.WATER_Y+.3){[pl.x,pl.z]=safe;pl.y=W.floorAt(...safe);pl.air=false}else if(!pl.air)safe=[pl.x,pl.z];
  if(pl.speed>.25){let e=Math.atan2(-pl.dx,-pl.dz)-pl.face;e=Math.atan2(Math.sin(e),Math.cos(e));pl.face+=e*Math.min(1,dt*11)}me.update(dt,pl.x,pl.y,pl.z,pl.face,pl.speed,pl.air);
  if(!pl.air&&pl.speed>.4){stepAcc+=pl.speed*dt;if(stepAcc>(pl.speed>4?1.9:.8)){stepAcc=0;const c=W.ground(pl.x,pl.z);snd.step(pl.y>W.height(pl.x,pl.z)+.35?'wood':[0,5,9].includes(c)?'grass':c==7?'gravel':'hard',pl.speed>4)}bob+=pl.speed*dt}
  me.root.visible=pl.view==3;const hy=pl.y+1.64;
  if(pl.view==1){cam.position.set(pl.x,hy+Math.sin(bob*(pl.speed>4?3.3:7))*.018*Math.min(1,pl.speed/2),pl.z);cam.rotation.set(pl.pitch,pl.yaw,0,'YXZ')}else chase(dt,pl.x,hy,pl.z,3.4,.42)}
// third-person camera that will not go through walls or ground. Vehicles use it too.
export function chase(dt,x0,y0,z0,dist,side=0,skip=null){const p=pl.pitch-.09,c=Math.cos(p),bx=Math.sin(pl.yaw)*c,by=-Math.sin(p),bz=Math.cos(pl.yaw)*c,ox=Math.cos(pl.yaw)*side,oz=-Math.sin(pl.yaw)*side;let D=dist;for(let d=.5;d<=dist;d+=.25){const x=x0+ox+bx*d,z=z0+oz+bz*d,y=y0+by*d;let hit=y<W.floorAt(x,z,y+.5)+.25;if(!hit)for(const o of near(x,z)){if(o===skip||y>o.y1||y<o.y0)continue;if(o.p?W.inPoly(x,z,o.p):o.r>.45&&Math.hypot(x-o.x,z-o.z)<o.r){hit=true;break}}if(hit){D=Math.max(.6,d-.35);break}}camD+=(D-camD)*Math.min(1,dt*(D<camD?22:4));cam.position.set(x0+ox+bx*camD,y0+by*camD,z0+oz+bz*camD);cam.rotation.set(pl.pitch-.03,pl.yaw,0,'YXZ');if(camD<1&&!pl.vehicle)me.root.visible=false}ctx.chase=chase;
function fly(dt,i){const v=(i.run?34:11)*dt,c=Math.cos(pl.pitch),d=new THREE.Vector3(-Math.sin(pl.yaw)*c,Math.sin(pl.pitch),-Math.cos(pl.yaw)*c);cam.position.addScaledVector(d,i.f*v).addScaledVector(new THREE.Vector3(Math.cos(pl.yaw),0,-Math.sin(pl.yaw)),i.s*v);cam.position.y+=((i.up||i.space?1:0)-(i.down?1:0))*v*.7;const p=cam.position;p.x=Math.max(W.BOUNDS.x0,Math.min(W.BOUNDS.x1,p.x));p.z=Math.max(W.BOUNDS.z0,Math.min(W.BOUNDS.z1,p.z));p.y=Math.min(220,Math.max(W.floorAt(p.x,p.z)+.5,p.y));cam.rotation.set(pl.pitch,pl.yaw,0,'YXZ')}
export function frame(dt,now){U.uTime.value=now;nf++;const live=ctx.playing&&!ctx.menu,i=live?input():{f:0,s:0},V=ctx.mods.vehicles;atmo.advance?.(dt);
  if(pl.drone)fly(dt,i);else if(pl.vehicle&&V)V.control(dt,i,pl,cam);else walk(dt,i);
  const focus=pl.drone?cam.position:pl;for(const n in ctx.mods)try{ctx.mods[n].update?.(dt,now,focus)}catch(e){if(!ctx.mods[n].err)console.error(n+' update: '+(e.stack||e));ctx.mods[n].err=1}
  if(nf%10==1)cull(cam.position.x,cam.position.z);atmo.update(cam,new THREE.Vector3(focus.x,W.height(focus.x,focus.z),focus.z));snd.update(dt,focus,atmo,ctx);UI.update(dt,now);if(nf%240==0&&live&&!pl.drone){store.set('pos',[pl.x,pl.z]);store.set('yaw',pl.yaw)}}
export function draw(){Post.render()}
const still=()=>{atmo.update(cam,new THREE.Vector3(pl.x,W.height(pl.x,pl.z),pl.z));draw()};
function loop(t){requestAnimationFrame(loop);const now=t/1000,raw=now-last,dt=Math.min(.05,raw);last=now;if(ctx.menu&&ctx.playing)return;frame(dt,now);if(!ctx.playing)UI.titleCam(now);draw();
  if(autoQ&&ctx.playing&&document.visibilityState=='visible'){cnt++;slow+=raw;if(cnt==90){const ms=slow/cnt*1000;cnt=0;slow=0;if(ms>26&&ctx.quality>0)setQ(ctx.quality-1)}}}
boot().catch(e=>{console.error(e.stack||e);$('bar').hidden=true;$('intro').textContent='The world could not load here. Try a current version of Chrome, Edge, Safari or Firefox on a computer with graphics turned on. ('+e.message+')'});
