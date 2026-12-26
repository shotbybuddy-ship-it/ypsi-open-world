// Screens and controls: title, on-screen readouts, big map, settings, stories, lanterns, keyboard and mouse.
import * as THREE from 'three'; import * as W from './world.js'; import {drawMap} from './map.js'; import {group,kit} from './kit.js'; import {addCircle} from './collide.js';
const $=i=>document.getElementById(i),clean=o=>({cloud:.12,rain:0,snowfall:0,fogAmt:0,snowG:undefined,...o});
export const WX={clear:clean({}),partly:clean({cloud:.45}),cloudy:clean({cloud:1}),rain:clean({cloud:1,rain:1}),snow:clean({cloud:.95,snowfall:1,snowG:.95}),fog:clean({cloud:.75,fogAmt:1})};
let ctx,api,pl,store,found,lan=[],cur=null,openS=null,hud=true,mode='',view={x:0,z:0,zoom:1},inv=null,north=false,msgT=0,lampL,lastStreet='',lastPlace='';
const set=(id,t)=>{const e=$(id);if(e.textContent!==t)e.textContent=t};
export function init(c,a){ctx=c;api=a;pl=c.pl;store=c.store;found=new Set(store.get('found',[]));
  // landmark markers and lanterns
  for(const s of W.STORIES){if(!kit.marker)break;const g=group('marker'),r=W.nearestRoad(...s.at);g.position.set(s.at[0],W.floorAt(...s.at),s.at[1]);if(r){const p=r.road.p;let b=1e9,A=0;for(let i=0;i<p.length-1;i++){const d=W.segDist(...s.at,p[i],p[i+1]);if(d<b){b=d;const dx=p[i+1][0]-p[i][0],dz=p[i+1][1]-p[i][1],cr=dx*(s.at[1]-p[i][1])-dz*(s.at[0]-p[i][0]),n=cr>0?[dz,-dx]:[-dz,dx];A=Math.atan2(n[0],n[1])}}g.rotation.y=A}c.scene.add(g);addCircle(...s.at,.5)}
  W.LANTERNS.forEach((l,i)=>{const g=kit.lantern?group('lantern'):new THREE.Group();g.position.set(l.at[0],W.floorAt(...l.at),l.at[1]);g.scale.setScalar(1.5);g.visible=!found.has(i);c.scene.add(g);lan.push(g)});lampL=new THREE.PointLight(0xffb35c,0,14,1.8);c.scene.add(lampL);
  $('season').value=c.atmo.season;$('wx').value=store.get('wx','partly');$('q').value=store.get('q','auto');lanternList();clock();
  $('go').onclick=()=>{$('title').hidden=true;$('hud').hidden=false;a.start();lock()};$('go').hidden=false;$('bar').hidden=true;$('go').focus();
  $('bV').onclick=()=>{flip();$('v').focus()};$('bM').onclick=()=>open('map');$('bS').onclick=()=>open('settings');for(const b of document.querySelectorAll('[data-close]'))b.onclick=()=>open('');$('story').querySelector('button').onclick=()=>{story(null);$('v').focus()};
  keysAndMouse();mapControls();settings()}
const lock=()=>{try{$('v').requestPointerLock?.()?.catch?.(()=>{})}catch{}},flip=()=>{pl.view=pl.view==3?1:3;store.set('view',pl.view)};
export function open(m){mode=m;ctx.menu=!!m;$('mapS').hidden=m!='map';$('setS').hidden=m!='settings';$('hud').hidden=!!m||!hud;ctx.keys.clear();if(m){document.exitPointerLock?.();if(m=='map'){view={x:pl.x,z:pl.z,zoom:1.7*dpr()};fit();redraw();raf()}else $('time').value=ctx.atmo.hour;document.querySelector('#'+(m=='map'?'mapS':'setS')+' [data-close]').focus()}else{$('v').focus();lock()}}
// ---------- full-screen map ----------
const dpr=()=>devicePixelRatio>1.4?2:1,fit=()=>{const c=$('big'),r=c.getBoundingClientRect();c.width=Math.round(r.width*dpr());c.height=Math.round(r.height*dpr())};
const redraw=()=>{inv=drawMap($('big'),view,{pl,found,big:true,t:performance.now()/1000,spots:ctx.mods.vehicles?.spots??[]}).inv};
const raf=()=>{if(mode=='map'){redraw();requestAnimationFrame(raf)}};
const zoomAt=(f,u,v)=>{const [x,z]=inv(u,v);view.zoom=Math.min(9,Math.max(.32,view.zoom*f));const c=$('big');view.x=x-(u-c.width/2)/view.zoom;view.z=z-(v-c.height/2)/view.zoom};
function mapControls(){const c=$('big');let d=null,moved=0;const P=e=>{const r=c.getBoundingClientRect();return[(e.clientX-r.left)*dpr(),(e.clientY-r.top)*dpr()]};
  c.onwheel=e=>{e.preventDefault();zoomAt(Math.exp(-e.deltaY*.0016),...P(e))};c.onpointerdown=e=>{d=P(e);moved=0;c.setPointerCapture(e.pointerId)};c.onpointermove=e=>{if(!d)return;const p=P(e);moved+=Math.hypot(p[0]-d[0],p[1]-d[1]);view.x-=(p[0]-d[0])/view.zoom;view.z-=(p[1]-d[1])/view.zoom;d=p};
  c.onpointerup=e=>{if(d&&moved<8){const [x,z]=inv(...P(e)),B=W.BOUNDS;if(x<B.x0+30||z<B.z0+30||x>B.x1-30||z>B.z1-30)set('mapMsg','That is past the edge of the map.');else if(W.ground(x,z)==W.C.WATER)set('mapMsg','That is the river. Pick a spot on land.');else{api.go(x,z);open('')}}d=null};
  $('zi').onclick=()=>zoomAt(1.5,c.width/2,c.height/2);$('zo').onclick=()=>zoomAt(1/1.5,c.width/2,c.height/2);$('zm').onclick=()=>{view.x=pl.x;view.z=pl.z;view.zoom=2.6*dpr()};$('za').onclick=()=>{view.x=(W.BOUNDS.x0+W.BOUNDS.x1)/2;view.z=(W.BOUNDS.z0+W.BOUNDS.z1)/2;view.zoom=Math.min(c.width/(W.BOUNDS.x1-W.BOUNDS.x0),c.height/(W.BOUNDS.z1-W.BOUNDS.z0))};
  $('jump').onchange=e=>{const p=W.PLACES[+e.target.value];if(p){api.go(p[1],p[2]);open('')}e.target.value=''};$('jump').append(...W.PLACES.map((p,i)=>new Option(p[0],i)));addEventListener('resize',()=>{if(mode=='map')fit()})}
// ---------- settings ----------
function settings(){const A=ctx.atmo,st=api.still;
  $('time').oninput=e=>{A.set({hour:Math.min(23.99,+e.target.value)});store.set('hour',A.hour);clock();st()};$('season').onchange=e=>{A.set({season:e.target.value,snowG:$('wx').value=='snow'?.95:undefined});store.set('season',e.target.value);st()};
  $('wx').onchange=e=>{A.set(WX[e.target.value]);store.set('wx',e.target.value);st()};$('flow').onchange=e=>A.flow=+e.target.value;$('q').onchange=e=>{api.setQ(e.target.value);st()};$('snd').onclick=()=>set('snd','Sound: '+(ctx.snd.toggle()?'on':'off'));$('nor').onchange=e=>{north=e.target.value=='1'};
  $('real').onclick=async()=>{const d=new Intl.DateTimeFormat('en-US',{timeZone:'America/Detroit',hour:'numeric',minute:'numeric',month:'numeric',hourCycle:'h23'}).formatToParts(new Date()),g=k=>+d.find(p=>p.type==k).value,mo=g('month'),season=mo<3||mo==12?'winter':mo<6?'spring':mo<9?'summer':'fall';A.set({hour:g('hour')+g('minute')/60,season,snowG:undefined});$('season').value=season;A.flow=1;$('flow').value='1';clock();st();set('msg','Time and season match Ypsilanti. Checking the weather.');
    try{const w=await api.liveWeather();A.set({...clean(w),snowG:w.snowfall?.95:undefined});st();set('msg',`Live from Willow Run Airport: ${w.text||'clear'}${w.tempF!=null?', '+w.tempF+'°F':''}.`)}catch{set('msg','Time and season match Ypsilanti. Live weather is blocked where this page is hosted, so pick it yourself above.')}}}
// ---------- keyboard and mouse ----------
function keysAndMouse(){const v=$('v'),K=ctx.keys;let drag=null;const look=(x,y)=>{pl.yaw-=x*.0022;pl.pitch=Math.max(-1.35,Math.min(1.35,pl.pitch-y*.002))};
  v.onclick=()=>{if(ctx.playing&&!ctx.menu&&!document.pointerLockElement)lock()};v.addEventListener('mousedown',e=>drag=[e.clientX,e.clientY]);addEventListener('mouseup',()=>drag=null);addEventListener('blur',()=>K.clear());
  addEventListener('mousemove',e=>{if(!ctx.playing||ctx.menu)return;if(document.pointerLockElement)look(Math.max(-160,Math.min(160,e.movementX)),Math.max(-160,Math.min(160,e.movementY)));else if(drag){look((e.clientX-drag[0])*1.6,(e.clientY-drag[1])*1.6);drag=[e.clientX,e.clientY]}});
  addEventListener('keydown',e=>{if(!ctx.playing||e.ctrlKey||e.metaKey||e.altKey)return;const c=e.code,form=/INPUT|SELECT/.test(e.target.tagName);if(c=='KeyM'||(c=='Escape'&&mode)){if(!e.repeat)open(c=='KeyM'&&mode!='map'?'map':'');e.preventDefault();return}
    if(c=='KeyO'&&!e.repeat&&!form){open(mode=='settings'?'':'settings');return}if(mode)return;if(/^(Space|Arrow)/.test(c)&&e.target.tagName!='BUTTON')e.preventDefault();if(e.repeat)return;K.add(c);
    if(c=='KeyV')flip();if(c=='KeyC'&&!pl.vehicle){pl.drone=!pl.drone;if(pl.drone){ctx.cam.position.y+=3;ctx.me.root.visible=true}}if(c=='KeyH'){hud=!hud;$('hud').hidden=!hud}
    if(c=='KeyE'&&!pl.drone){const V=ctx.mods.vehicles;if(openS)story(null);else if(pl.vehicle||V?.prompt?.())V.interact();else if(cur)story(cur)}});addEventListener('keyup',e=>K.delete(e.code))}
function story(s){openS=s;$('story').hidden=!s;if(!s)return;const e=$('story');e.querySelector('h2').textContent=s.t;e.querySelector('p').textContent=s.s;const r=new Set(store.get('read',[]));r.add(s.id);store.set('read',[...r]);e.querySelector('span').textContent=`${r.size} of ${W.STORIES.length} markers read`}
const lanternList=()=>{set('lan',`${found.size} of ${W.LANTERNS.length} lanterns`);$('ll').replaceChildren(...W.LANTERNS.map((l,i)=>{const e=document.createElement('li');e.textContent=l.t+(found.has(i)?' (found)':'');e.className=found.has(i)?'f':'';return e}))};
const clock=()=>{const H=ctx.atmo.hour,h=Math.floor(H),m=Math.floor((H-h)*60),s=`${(h+11)%12+1}:${String(m).padStart(2,'0')} ${h<12?'am':'pm'}`;set('clk',s);set('tl',s)};
function toast(t){set('place',t);$('place').classList.add('on');msgT=3.4}
export function update(dt,now){if(!ctx)return;
  lan.forEach((g,i)=>{if(found.has(i))return;g.rotation.y+=dt*.6;if(ctx.playing&&!pl.drone&&Math.hypot(g.position.x-pl.x,g.position.z-pl.z)<1.6&&Math.abs(g.position.y-pl.y)<2.2){found.add(i);g.visible=false;store.set('found',[...found]);ctx.snd.chime();toast(found.size==W.LANTERNS.length?'All twelve lanterns found':'Lantern found: '+W.LANTERNS[i].t);lanternList()}});
  if(msgT>0&&(msgT-=dt)<=0)$('place').classList.remove('on');if(!ctx.playing)return;
  cur=null;let sd=3.6;for(const s of W.STORIES){const d=Math.hypot(s.at[0]-pl.x,s.at[1]-pl.z);if(d<sd){sd=d;cur=s}}if(openS&&openS!==cur)story(null);const V=ctx.mods.vehicles,vp=V?.prompt?.(),nm=cur&&(/^(The|Tridge)/.test(cur.t)||/Island|Park|House|Block/.test(cur.t)?cur.t:'the '+cur.t);
  set('hint',pl.drone?'Drone camera. Fly with W A S D, E up, Q down. C to land.':openS?'':vp?vp:cur?'Press E to read about '+nm:'');
  if((update.n=(update.n??0)+1)%6)return;const a=W.whereAmI(pl.x,pl.z);set('street',a.street||'Ypsilanti');set('area',a.place);if(a.place&&a.place!=lastPlace&&msgT<=0){lastPlace=a.place;toast(a.place)}
  set('spd',pl.vehicle&&V?.active?`${V.active.name}, ${Math.round(Math.abs(V.active.speed??pl.speed)*2.237)} mph`:'');clock();
  let b=1e9,L=null;lan.forEach((g,i)=>{if(found.has(i))return;const d=Math.hypot(g.position.x-pl.x,g.position.z-pl.z);if(d<b){b=d;L=g}});if(L&&b<60){lampL.position.copy(L.position);lampL.position.y+=.6;lampL.intensity=ctx.atmo.night>.4?9:1.5}else lampL.intensity=0;
  if(hud){const c=$('mini'),k=c.clientWidth*dpr();if(c.width!=k)c.width=c.height=k;const z=(pl.vehicle?1.25:2.1)*dpr();drawMap(c,{x:pl.x,z:pl.z,zoom:z,rot:north?0:pl.yaw},{pl,found,t:now,spots:V?.spots??[]});$('nord').style.transform=`rotate(${north?0:pl.yaw}rad)`}}
export function titleCam(t){const x=62-Math.sin(t*.04)*14,z=5.5;ctx.cam.position.set(x,W.floorAt(x,z)+2.1,z);ctx.cam.rotation.set(.03,1.5+Math.sin(t*.05)*.07,0,'YXZ');if(ctx.me)ctx.me.root.visible=false}
