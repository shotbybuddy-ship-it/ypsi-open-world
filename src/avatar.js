// People. One skinned mesh each, built by tools/people.py from the CC0 MakeHuman base, moved entirely by the code below
// (gait curves from published normal-walking joint angles, inverse kinematics for idling, sitting and riding).
// API: await Avatar.create({player,seed,who}) -> avatar; avatar.root (Group); avatar.update(dt,x,y,z,yaw,speed,air);
//      avatar.pose(name|null, phase, lean, opts). Conventions for poses (metres, avatar faces -z, +x is its right hand):
//      root origin is ALWAYS on the ground or floor under the feet, directly below the hips. Call pose() every frame, before or after update().
//      name       where things are by default (agreed with vehicles.js)                              phase                          lean
//      ride_bike  hips y .98, grips y 1.04 z -.62 x +-.29, crank centre y .30 z -.18, crank .17      crank angle (rad, 0 = right foot down)    roll (rad), upper body only
//      scooter    deck y .13, grips y .98 z -.38 x +-.22                                              kick 0..2pi (0 = foot on deck)
//      sit        seat y .45        drive  seat y .30 above the car floor, wheel hands x +-.17 y .72 z -.42; lean = steering -1..1
//      paddle     seat y .10 above the hull floor, legs forward; phase = stroke, left blade in at 0, right at pi. avatar.shaft = {p:Vector3,q:Quaternion}
//                 in root space places the paddle after update(): its long axis is local x, the hands hold it at x +-.30
//      phone, pockets, lean_wall, talk: standing variations for people waiting about
//      opts may override {seat:y, hands:[x,y,z], feet:[x,y,z] (crank centre for the bike), floor:y}
//      avatar.hideHead(true) for first person views from inside the body.
import * as THREE from 'three'; import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js'; import {U} from './materials.js';
const {Vector3:V3,Quaternion:Q}=THREE,S=Math.sin,C=Math.cos,PI=Math.PI,TAU=PI*2,ss=(a,b,x)=>{const t=Math.min(1,Math.max(0,(x-a)/(b-a)));return t*t*(3-2*t)},mix=(a,b,t)=>a+(b-a)*t,clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
// ---------- wardrobe: cloth textures are neutral grey, these colours multiply them. [top, trousers, hat or bag, trim] ----------
const T=(...h)=>h, WARD={
  p0:[T(0x2f3133,0x2f3b4c,0x2b2d30,0x4a3627)],
  p1:[T(0x2c3442,0x44413b,0),T(0x4b4a3c,0x2c2d30,0),T(0x6a5f4d,0x35383d,0),T(0x3a3b3d,0x5c5140,0)],
  p2:[T(0x1d1e21,0x29313d,0),T(0x4a2329,0x202226,0),T(0x5b584f,0x2c3848,0),T(0x27333a,0x1f2125,0)],
  p3:[T(0x6f7072,0x3b4a5e,0x25282c),T(0x33443a,0x2a3340,0x4c4438),T(0x552b2f,0x3d4c60,0x2a3342),T(0x8b8377,0x24272c,0x2b2c2e)],
  p4:[T(0x232427,0x36414f,0),T(0x5c5d5f,0x222327,0),T(0x33405a,0x2d3540,0),T(0x5a4a38,0x26282c,0)],
  p5:[T(0x6b5030,0x4a4337,0x2f3133,0x6b6c6d),T(0x2e3a33,0x3a3c40,0x5a3a24,0x2a2b2d),T(0x33353a,0x5a503e,0x3a3f46,0x555659)],
  p6:[T(0x2a3038,0x2a2b2e,0x35383b),T(0x4d5046,0x4c4537,0x26272a),T(0x1f2022,0x4a4d52,0x46403a)],
  p7:[T(0x6d5840,0x26272a,0x3a2226,0x7a7064),T(0x25262a,0x2c2d31,0x54504a,0x5a2c30),T(0x45303a,0x232428,0x2a2a2e,0x6f6a62)],
  p8:[T(0x3f4a3c,0x3c4a5a,0x2c2d30),T(0x33383f,0x3a4350,0x6b4a2c),T(0x5a4632,0x303a48,0x35393d)],
  p9:[T(0x3b3d42,0x1e1f22,0),T(0x5e4a3a,0x222327,0),T(0x2b3a38,0x25262a,0),T(0x6b6358,0x1f2023,0)]};
const FAR=20,VANISH=130; let lib=null,loading=null; const texL=new THREE.TextureLoader(),sets={};
const tex=(f,srgb)=>texL.loadAsync('assets/people/'+f).then(t=>{t.flipY=false;t.anisotropy=4;if(srgb)t.colorSpace=THREE.SRGBColorSpace;return t});
async function load(){return lib??(loading??=new GLTFLoader().loadAsync('assets/people.glb').then(g=>{const x=g.userData,L={bones:x.bones,parent:x.parent,people:x.people,geo:{}};g.scene.updateMatrixWorld(true);g.scene.traverse(m=>{if(!m.isMesh)return;const a=m.geometry,p=a.attributes.position,o=new THREE.BufferGeometry(),f=new Float32Array(p.count*3),v=new V3(),r=new Uint8Array(p.count);for(let i=0;i<p.count;i++){v.fromBufferAttribute(p,i).applyMatrix4(m.matrixWorld).toArray(f,i*3);r[i]=Math.round(a.attributes.color.getX(i)*255)}
    o.setAttribute('position',new THREE.BufferAttribute(f,3));for(const k of ['normal','uv','skinIndex','skinWeight'])o.setAttribute(k,a.attributes[k]);o.setAttribute('reg',new THREE.BufferAttribute(r,1));o.setIndex(a.index);o.boundingSphere=new THREE.Sphere(new V3(0,.95,0),1.25);L.geo[m.name]=o});return lib=L}))}
const textures=n=>sets[n]??=Promise.all([tex(n+'_c.webp',true),tex(n+'_n.webp')]);
// one small tiling weave so cloth keeps some texture when you stand close
let weave=null; const cloth=()=>{if(weave)return weave;const n=64,d=new Uint8Array(n*n*4);for(let y=0;y<n;y++)for(let x=0;x<n;x++){const t=(x+y)%4<2?1:0,q=(x-y+64)%8<4?1:0,r=(S(x*12.9898+y*78.233)*43758.5453)%1,v=128+(t?16:-16)+(q?7:-7)+Math.abs(r)*34-17,i=(y*n+x)*4;d[i]=d[i+1]=d[i+2]=v;d[i+3]=255}weave=new THREE.DataTexture(d,n,n);weave.wrapS=weave.wrapT=THREE.RepeatWrapping;weave.generateMipmaps=true;weave.minFilter=THREE.LinearMipmapLinearFilter;weave.magFilter=THREE.LinearFilter;weave.needsUpdate=true;return weave};
function material(c,n,tints){const m=new THREE.MeshStandardMaterial({map:c,normalMap:n,roughness:1,alphaTest:.42,side:THREE.DoubleSide});m.name='people';const tint=Array.from({length:9},()=>new V3(1,1,1)),K=new THREE.Color(),set=(i,h)=>{K.set(h);tint[i].set(K.r,K.g,K.b).multiplyScalar(1/.36)};set(1,tints[0]);set(2,tints[1]);set(4,tints[2]);set(8,tints[3]??tints[0]);
  m.onBeforeCompile=s=>{Object.assign(s.uniforms,{uTint:{value:tint},uWeave:{value:cloth()},uWet:U.uWet,uDay:U.uDay});
    s.vertexShader=s.vertexShader.replace('#include <common>','#include <common>\nattribute float reg;varying float vReg;').replace('#include <begin_vertex>','#include <begin_vertex>\nvReg=reg;');
    s.fragmentShader=s.fragmentShader.replace('#include <common>','#include <common>\nvarying float vReg;uniform vec3 uTint[9];uniform sampler2D uWeave;uniform float uWet,uDay;float gWeave=0.;float gSkin=0.;')
     .replace('#include <map_fragment>',`vec4 tc=texture2D(map,vMapUv);int rg=int(vReg+.5);gSkin=rg==0?1.:0.;vec3 tn=vec3(1.);if(rg==1)tn=uTint[1];else if(rg==2)tn=uTint[2];else if(rg==4)tn=uTint[4];else if(rg==8)tn=uTint[8];
      if(rg==1||rg==2||rg==4||rg==8)gWeave=texture2D(uWeave,vMapUv*22.).r-.5;diffuseColor*=vec4(tc.rgb*tn*(1.+gWeave*.55),rg==5?tc.a:1.);if(rg!=6)diffuseColor.rgb*=1.-.28*uWet*clamp(vNormal.y*.6+.5,0.,1.);`)
     .replace('#include <roughnessmap_fragment>','vec3 tnr=texture2D(normalMap,vNormalMapUv).xyz;float roughnessFactor=clamp(tnr.b*mix(1.,.78,uWet),.06,1.);')
     .replace('#include <normal_fragment_maps>','vec3 mapN=vec3(tnr.xy*2.-1.,0.);mapN.z=sqrt(max(.04,1.-dot(mapN.xy,mapN.xy)));normal=normalize(tbn*mapN);')
     // light bleeds a little through skin and round its edges
     .replace('#include <lights_fragment_end>',`#include <lights_fragment_end>\n{float w=pow(1.-clamp(dot(normal,geometryViewDir),0.,1.),2.);reflectedLight.indirectDiffuse*=mix(vec3(1.),vec3(1.10,1.0,.96),gSkin);reflectedLight.directDiffuse+=gSkin*reflectedLight.directDiffuse*vec3(.16,.05,.02);reflectedLight.indirectDiffuse+=(1.-gSkin)*w*reflectedLight.indirectDiffuse*.12;}`)};
  m.customProgramCacheKey=()=>'people1';return m}
// ---------- motion data: joint angles over one stride, heel strike at 0, in degrees. Flexion is positive ----------
const curve=(a,n=64)=>{const N=a.length,o=new Float32Array(n+1);for(let i=0;i<=n;i++){const x=i/n*N,k=Math.floor(x),t=x-k,g=j=>a[((k+j)%N+N)%N];o[i]=(g(0)+.5*t*(g(1)-g(-1)+t*(2*g(-1)-5*g(0)+4*g(1)-g(2)+t*(3*(g(0)-g(1))+g(2)-g(-1)))))*PI/180}return o},at=(c,p)=>{p=(p-Math.floor(p))*64;const i=p|0;return c[i]+(c[i+1]-c[i])*(p-i)};
const WALK={hip:curve([27,26,23,18,13,8,3,-2,-7,-10,-11,-8,-1,9,19,27,32,33,31,28]),knee:curve([4,10,16,18,16,13,9,6,5,6,11,21,36,51,60,59,48,30,12,3]),ank:curve([0,-6,-3,2,5,7,8,10,11,10,3,-10,-18,-14,-7,-2,1,2,2,1])};
const RUN={hip:curve([38,35,28,19,9,0,-7,-12,-11,-5,5,17,29,40,49,54,55,52,47,42]),knee:curve([18,30,40,43,38,30,22,19,27,45,66,86,99,104,98,82,58,34,20,15]),ank:curve([4,12,21,23,18,8,-6,-18,-20,-14,-7,-2,1,3,5,6,7,7,6,5])};
const X=new V3(1,0,0),v1=new V3(),v2=new V3(),v3=new V3(),v4=new V3(),v5=new V3(),q1=new Q(),q2=new Q(),q3=new Q(),m1=new THREE.Matrix4(),m2=new THREE.Matrix4(),e1=new THREE.Euler();
const basis=(m,y,pole)=>{const Y=v4.copy(y).normalize(),P=v5.copy(pole).addScaledVector(Y,-pole.dot(Y)).normalize();return m.makeBasis(new V3().crossVectors(Y,P),Y.clone(),P.clone())}; // columns: hinge, limb, pole side
const FWD=new V3(0,0,-1),BACK=new V3(0,0,1);
// two bone reach. a,b: rest offsets, t: target from the first joint, all in the parent's space. Returns [upper, lower] rotations
function reach(a,b,rest,t,pole,qa,qb){const la=a.length(),lb=b.length();let d=t.length();d=clamp(d,Math.abs(la-lb)+.02,(la+lb)*.9985);const D=v1.copy(t).normalize(),x=(la*la-lb*lb+d*d)/(2*d),h=Math.sqrt(Math.max(0,la*la-x*x)),P=v2.copy(pole).addScaledVector(D,-pole.dot(D)).normalize(),E=new V3().addScaledVector(D,x).addScaledVector(P,h),L=new V3().addScaledVector(D,d).sub(E),PO=pole.clone();
  basis(m1,E,PO);basis(m2,a,rest);qa.setFromRotationMatrix(m1.multiply(m2.transpose()));basis(m1,L,PO);basis(m2,b,rest);qb.setFromRotationMatrix(m1.multiply(m2.transpose()));qb.premultiply(q3.copy(qa).invert())}
const damp=(dt,k)=>1-Math.exp(-dt*k);
export class Avatar{
  // who: a key of WARD; seed picks someone. The mesh arrives with create(); the constructor alone gives a skeleton without a body.
  static async create(o={}){const L=await load().catch(e=>(console.warn('people.glb: '+e.message),null));if(!L)return new Avatar(o,null);const names=Object.keys(L.people).filter(n=>n!='p0'),r=n=>{const s=S((o.seed??Math.random()*999)*12.9898+n*78.233)*43758.5453;return s-Math.floor(s)},who=o.who??(o.player||!names.length?'p0':names[Math.floor(r(1)*names.length)]);const [c,n]=await textures(who);const w=WARD[who]??WARD.p0;return new Avatar({...o,who,rnd:r,tex:[c,n],tints:o.tints??(o.player?w[0]:w[Math.floor(r(2)*w.length)])},L)}
  constructor(o={},L=lib){this.root=new THREE.Group();this.o=o;const r=o.rnd??(()=>Math.random());this.B={};this.J={};this.ok=!!(L&&o.who);
    this.st={arm:.75+r(3)*.5,sway:.7+r(4)*.7,slouch:(r(5)-.3)*.06,pace:.94+r(6)*.12,toe:(r(7)-.2)*.12,side:r(8)<.5?-1:1};
    this.ph=r(9);this.t=r(10)*50;this.v=0;this.air=0;this.amt=0;this.run=0;this.yaw0=null;this.turn=0;this.hy=null;this.shaft={p:new V3(),q:new Q()};this.look={t:0,y:0,p:0,cy:0,cp:0,ey:0,ep:0};this.blink=1+r(11)*3;this.shift={t:2+r(12)*5,s:this.st.side,k:this.st.side};this.ps=null;this.pk=0;this.gl={y:0,on:0};
    if(!this.ok)return;const P=L.people[o.who],j=P.j;L.bones.forEach((n,i)=>{const b=new THREE.Bone();b.name=n;this.B[n]=b;this.J[n]=new V3(j[i*3],j[i*3+1],j[i*3+2])});const list=L.bones.map(n=>this.B[n]);L.bones.forEach((n,i)=>{const p=L.parent[i];if(p<0)this.root.add(this.B[n]);else list[p].add(this.B[n]);this.B[n].position.copy(this.J[n]);if(p>=0)this.B[n].position.sub(this.J[L.bones[p]])});
    this.root.updateMatrixWorld(true);this.skel=new THREE.Skeleton(list);this.mat=material(...o.tex,o.tints);this.mesh=[0,1].map(l=>{const m=new THREE.SkinnedMesh(L.geo[o.who+'_'+l],this.mat);m.boundingSphere=new THREE.Sphere(new V3(0,.95,0),1.35);m.castShadow=m.receiveShadow=true;m.visible=l==0;this.root.add(m);m.updateMatrixWorld(true);m.bind(this.skel);return m});
    const J=this.J;this.len={};for(const s of 'LR'){this.len[s]={th:J['shin'+s].clone().sub(J['thigh'+s]),sh:J['foot'+s].clone().sub(J['shin'+s]),ar:J['fore'+s].clone().sub(J['arm'+s]),fo:J['hand'+s].clone().sub(J['fore'+s]),ankle:J['foot'+s].y,toe:J['toe'+s].clone().sub(J['foot'+s])};this.len[s].grip=J['fing'+s].clone().lerp(J['tip'+s],.55).sub(J['hand'+s])}
    this.hip0=J.hips.y;this.scale=P.h/1.78;this.leg=J.hips.y;this.zero()}
  zero(){for(const n in this.B)this.B[n].quaternion.identity();this.B.hips?.position.copy(this.J.hips)}
  // level of detail: call with the distance to the eye. Returns false when hidden
  lod(d,shadow=true){if(!this.ok)return false;const on=d<VANISH;this.root.visible=on;if(on){this.mesh[0].visible=d<FAR;this.mesh[1].visible=d>=FAR;this.mesh[1].castShadow=shadow&&d<45}return on}
  hideHead(h){this.ok&&this.B.head.scale.setScalar(h?.001:1)}
  pose(name,phase=0,lean=0,opts={}){if(name&&(!this.ps||this.ps.name!=name))this.pk=0;this.ps=name?{name,phase,lean,opts}:null}
  R(n,x,y=0,z=0){this.B[n].quaternion.setFromEuler(e1.set(x,y,z,'YXZ'));return this}
  // speed in m/s along heading; everything else follows from it
  update(dt,x,y,z,yaw,speed,air=false){this.root.position.set(x,y,z);this.root.rotation.y=yaw;if(!this.ok||!this.root.visible)return;this.t+=dt;const st=this.st;
    let w=this.yaw0===null?0:yaw-this.yaw0;this.yaw0=yaw;w=Math.atan2(S(w),C(w))/Math.max(dt,.001);this.turn+=(clamp(w,-4,4)-this.turn)*damp(dt,5);
    this.v+=(speed-this.v)*damp(dt,9);const v=Math.abs(this.v),run=ss(2.5,3.9,v);this.run=run;const amt=ss(.04,.9,v);this.amt=amt;this.air+=((air?1:0)-this.air)*damp(dt,air?9:12);
    const stride=mix(1.42*Math.sqrt(v/1.3),1.15+.43*v,run)*this.scale*st.pace;if(v>.03)this.ph=(this.ph+dt*this.v/Math.max(stride,.45)+1)%1;
    this.face(dt);const p=this.ps;if(p&&!STAND[p.name]){this.zero();this['p_'+p.name]?.(p);this.breathe(.7);this.eyes();this.gl.on=0;return}
    if(amt<.02&&this.air<.05)this.idle(dt,p);else this.gait(dt,amt,run,p)}
  // ---- walking and running ----
  gait(dt,amt,run,p){const B=this.B,st=this.st,f=this.ph,s2=TAU*f,A=.5+.5*clamp(this.v/1.35,.2,1.12),J=this.J;this.zero();const leg=(s,ph,k)=>{const h=mix(at(WALK.hip,ph)*A,at(RUN.hip,ph)*mix(.82,1.08,ss(3.5,6.4,this.v)),run),n=mix(at(WALK.knee,ph)*mix(.8,1,A),at(RUN.knee,ph)*mix(.8,1,ss(3,6,this.v)),run),a=mix(at(WALK.ank,ph),at(RUN.ank,ph),run);
        this.R('thigh'+s,h*amt,-k*st.toe*.5*amt,k*(.012+.03*run)*amt);this.R('shin'+s,-n*amt-.02);const push=mix(ss(.40,.55,ph)*ss(.68,.58,ph),ss(.20,.34,ph)*ss(.46,.38,ph),run);this.R('foot'+s,a*amt+.02-push*.10*amt);this.R('toe'+s,push*.50*amt)};
    leg('R',f,1);leg('L',(f+.5)%1,-1); // f = 0: right heel lands
    // pelvis leads the forward leg, drops on the swinging side and shifts over the standing foot; chest and arms go the other way
    const yawP=C(s2)*mix(.075,.13,run)*amt,roll=S(s2)*mix(.045,.05,run)*st.sway*amt,shift=S(s2+.25)*mix(.020,.008,run)*amt,fl=mix(.03,.11,run)*amt,H=B.hips;H.position.x+=shift;this.R('hips',-fl*.55,yawP,-roll+this.turn*this.v*.010);
    const cy=-C(s2+.12)*mix(.085,.16,run)*amt*st.arm;this.R('spine',-fl*.25-.01,-yawP*.55+cy*.30,roll*.65);this.R('chest',-fl*.20,-yawP*.45+cy*.35,roll*.30);this.R('upper',-.02-st.slouch,cy*.35,roll*.15-.0);this.R('neck',fl*.35+st.slouch,-cy*.45,-.0);const l=this.look;this.R('head',fl*.55+l.cp+S(s2*2)*.010*amt+st.slouch*.3,l.cy-cy*.5,0);
    if(p)this.arms(p,1);else for(const [s,k,q] of [['R',1,f+.5],['L',-1,f]]){const c=-C(TAU*q-.35)*-1,sw=c*mix(.30,.62,run)*amt*st.arm,back=Math.max(0,-c);this.R('clav'+s,0,k*c*.05*amt,k*.0);this.R('arm'+s,sw+mix(.02,.02,run)-run*.18*amt,k*(-.05-.15*run*amt)*1,k*mix(-.045,.09,run));this.R('fore'+s,mix(.10+.16*Math.max(0,c)*amt,1.22+.28*c,run),k*(.05+.45*run),0);this.R('hand'+s,.04-.10*c*amt,0,0);this.curl(s,mix(.12,.75,run))}
    this.breathe(1+run*2);this.eyes();
    // stand on whichever sole is lowest; add flight when running
    let low=1e9;for(const s of 'LR')low=Math.min(low,this.sole(s));const fly=(f*2%1),lift=run*amt*.055*Math.max(0,S(clamp((fly-.68)/.32,0,1)*PI)),want=H.position.y-low+lift;this.hy=this.hy===null||this.gl.on?want:this.hy+(want-this.hy)*damp(dt,30);this.gl.on=0;H.position.y=this.hy+this.air*.02;
    if(this.air>.02){const a=this.air;q1.setFromAxisAngle(X,.55);B.thighR.quaternion.slerp(q1,a*.8);q1.setFromAxisAngle(X,-1.05);B.shinR.quaternion.slerp(q1,a*.8);q1.setFromAxisAngle(X,.05);B.thighL.quaternion.slerp(q1,a*.7);q1.setFromAxisAngle(X,-.55);B.shinL.quaternion.slerp(q1,a*.7);for(const [s,k] of [['R',1],['L',-1]]){B['foot'+s].quaternion.slerp(q1.setFromAxisAngle(X,-.35),a);if(!p){B['arm'+s].quaternion.slerp(q1.setFromEuler(e1.set(.35,0,k*.38)),a*.7);B['fore'+s].quaternion.slerp(q1.setFromAxisAngle(X,.7),a*.7)}}}}
  // height of the lowest point of a shoe above the root, from the joint chain
  sole(s){const B=this.B,L=this.len[s];q1.copy(B.hips.quaternion);v1.copy(B['thigh'+s].position).applyQuaternion(q1).add(B.hips.position);q1.multiply(B['thigh'+s].quaternion);v1.add(v2.copy(L.th).applyQuaternion(q1));q1.multiply(B['shin'+s].quaternion);v1.add(v2.copy(L.sh).applyQuaternion(q1));q1.multiply(B['foot'+s].quaternion);const h=v2.set(0,-L.ankle,.055).applyQuaternion(q1).y,m=v2.set(L.toe.x,-L.ankle,L.toe.z).applyQuaternion(q1).y;q1.multiply(B['toe'+s].quaternion);const t=m+v2.set(0,0,-.07).applyQuaternion(q1).y;return v1.y+Math.min(h,m,t)}
  // ---- standing: weight goes from one leg to the other, feet stay put ----
  idle(dt,p){const st=this.st,h=this.shift,t=this.t;this.zero();h.t-=dt;if(h.t<0){h.t=5+((S(t*91.7)+1)*4.5);h.s=-h.s*(S(t*37.1)>-.75?1:-1)*1;h.a=.6+.4*S(t*53.3)}h.k+=(h.s*(h.a??.8)-h.k)*damp(dt,1.7);const k=h.k,H=this.B.hips,sw=S(t*.53)*.004+S(t*.91+1)*.003;H.position.x+=k*.034+sw;H.position.y-=.012+.010*Math.abs(k);H.position.z+=.010+S(t*.41)*.004;this.R('hips',-.02,k*.05,k*.045);this.R('spine',.0,-k*.02,-k*.035);this.R('chest',-.015,-k*.02,-k*.022);this.R('upper',-.03-st.slouch,-k*.02,k*.012);const l=this.look;this.R('neck',.02+st.slouch+l.cp*.35,l.cy*.35,0);this.R('head',.02+l.cp*.65,l.cy*.65,-k*.02+l.cy*.05);
    for(const [s,g] of [['R',1],['L',-1]]){const free=Math.max(0,-g*k);this.foot(s,v3.set(this.J['foot'+s].x+g*.012,this.len[s].ankle,this.J['foot'+s].z-free*.05+(g>0?.02:-.015)),-g*(.13+st.toe*.6+free*.12),0)}
    if(p)this.arms(p,0);else for(const [s,g] of [['R',1],['L',-1]]){this.R('arm'+s,.02+S(t*.7+g)*.012,-g*.06,-g*(.035-k*g*.02));this.R('fore'+s,.05+S(t*.6+g*2)*.015,g*.08);this.R('hand'+s,.05);this.curl(s,.14)}
    this.breathe(1);this.eyes();this.hy=null}
  // leg to an ankle position in root space. turn = toe direction, pitch = foot tilt (+ toes up)
  foot(s,t,turn=0,pitch=0,pole=FWD){const B=this.B,L=this.len[s],H=B.hips;q2.copy(H.quaternion).invert();const T=t.clone().sub(H.position).applyQuaternion(q2).sub(B['thigh'+s].position),P=pole.clone().applyQuaternion(q2);reach(L.th,L.sh,FWD,T,P,B['thigh'+s].quaternion,B['shin'+s].quaternion);q1.copy(H.quaternion).multiply(B['thigh'+s].quaternion).multiply(B['shin'+s].quaternion).invert();B['foot'+s].quaternion.setFromEuler(e1.set(pitch,turn,0,'YXZ')).premultiply(q1);B['toe'+s].quaternion.identity()}
  // hand to a grip point in root space, fingers along f, palm towards n. pole = where the elbow points
  hand(s,g,f,n,pole,curl=.8){const B=this.B,L=this.len[s],k=s=='R'?1:-1;v1.copy(this.chain('clav'+s));const Q0=this.cq.clone(),O=new V3().copy(B['arm'+s].position).applyQuaternion(Q0).add(this.cp),F=f.clone().normalize(),N=n.clone().addScaledVector(F,-n.dot(F)).normalize();
    // desired hand frame against its rest frame (fingers down, palm to the thigh)
    const rf=L.grip.clone().normalize(),rn=new V3(-k,0,0).addScaledVector(rf,k*rf.x).normalize(),M=(a,b)=>new THREE.Matrix4().makeBasis(a,b,new V3().crossVectors(a,b)),hq=new Q().setFromRotationMatrix(M(F,N).multiply(M(rf,rn).transpose())),wr=g.clone().sub(L.grip.clone().addScaledVector(rn,.022).applyQuaternion(hq)),inv=Q0.clone().invert();
    reach(L.ar,L.fo,BACK,wr.sub(O).applyQuaternion(inv),pole.clone().applyQuaternion(inv),B['arm'+s].quaternion,B['fore'+s].quaternion);const w=Q0.multiply(B['arm'+s].quaternion).multiply(B['fore'+s].quaternion).invert().multiply(hq);
    // share the twist of the wrist with the forearm
    const ax=L.fo.clone().normalize(),d=w.x*ax.x+w.y*ax.y+w.z*ax.z,tw=new Q(ax.x*d,ax.y*d,ax.z*d,w.w).normalize(),half=new Q().slerp(tw,.55);B['fore'+s].quaternion.multiply(half);B['hand'+s].quaternion.copy(half.invert().multiply(w));this.curl(s,curl)}
  chain(n){const c=[];let b=this.B[n];while(b&&b!==this.root){c.push(b);b=b.parent}const q=this.cq??=new Q(),p=this.cp??=new V3();q.identity();p.set(0,0,0);for(let i=c.length-1;i>=0;i--){p.add(v2.copy(c[i].position).applyQuaternion(q));q.multiply(c[i].quaternion)}return p}
  curl(s,a){const k=s=='R'?1:-1;for(const [n,m] of [['fing',1.25],['tip',1.5]])this.B[n+s].quaternion.setFromEuler(e1.set(0,0,-k*a*m));this.B['thumb'+s].quaternion.setFromEuler(e1.set(a*.25,0,-k*a*.45))}
  breathe(a){const b=S(this.t*(1.55+a*.25))*.011*a;for(const [n,m] of [['chest',.5],['upper',.6],['neck',-.7],['clavL',.2],['clavR',.2]])this.B[n].quaternion.multiply(q1.setFromAxisAngle(X,b*m));for(const [s,k] of [['R',1],['L',-1]])this.B['clav'+s].quaternion.multiply(q1.setFromAxisAngle(v1.set(0,0,1),k*(b*.8+.004)))}
  // ---- glances and blinks ----
  face(dt){const l=this.look;l.t-=dt;if(l.t<0){const a=S(this.t*133.7),b=S(this.t*71.3),c=(S(this.t*211.1)+1)/2,big=c>.72;l.y=a*(big?.62:.20)*(this.amt>.5?.7:1);l.p=-.05+b*.07;l.t=big?.8+c*1.6:1.4+c*3.4;if(!big&&c<.3){l.y*=.3}}if(this.gl.look){l.y=this.gl.look[0];l.p=this.gl.look[1]}
    const g=damp(dt,4.2);l.cy+=(l.y*.8-l.cy)*g;l.cp+=(l.p-l.cp)*g;const e=damp(dt,26);l.ey+=(clamp(l.y-l.cy,-.34,.34)+S(this.t*2.3)*.008-l.ey)*e;l.ep+=(clamp(l.p-l.cp,-.2,.2)-l.ep)*e;this.blink-=dt;if(this.blink<-.17)this.blink=1.6+(S(this.t*57.7)+1)*2.1}
  eyes(){const l=this.look,b=this.blink<0?S(-this.blink/.17*PI):0;for(const n of ['eyeL','eyeR'])this.R(n,l.ep,l.ey);this.R('lid',-b*.50+Math.min(0,l.ep)*.35-.03)}
  // ---- what the arms do while standing or strolling ----
  arms(p,walk){const n=p.name,k=this.st.side,t=this.t;if(n=='phone'){const s=k>0?'R':'L',o=k>0?'L':'R';this.R('clav'+s,0,0,0);this.R('arm'+s,.42+S(t*.8)*.01,k*.10,-k*.06);this.R('fore'+s,1.45,k*.62,0);this.R('hand'+s,.10,k*.5,0);this.curl(s,.55);this.R('arm'+o,0,k*.06,k*.03);this.R('fore'+o,.12);this.curl(o,.2);this.B.head.quaternion.multiply(q1.setFromAxisAngle(X,-.34));this.B.neck.quaternion.multiply(q1.setFromAxisAngle(X,-.16))}
    else if(n=='talk'){const g=S(t*2.1)*.5+S(t*3.7+1)*.3,on=ss(-.2,.5,S(t*.37+this.st.arm*9));for(const [s,q] of [['R',1],['L',-1]]){const a=on*(q==k?1:.35);this.R('arm'+s,.05+a*(.28+.08*g),q*a*.15,q*(a*.05-.03));this.R('fore'+s,.10+a*(1.05+.28*g),q*a*.55);this.R('hand'+s,.05-.2*g*a,q*a*-.4);this.curl(s,.18)}}
    else for(const [s,q] of [['R',1],['L',-1]]){const sw=walk?S(TAU*this.ph)*q*.05:0;this.R('clav'+s,0,0,q*.05);this.R('arm'+s,-.30+sw,q*.18,q*.10);this.R('fore'+s,.62,q*.62,0);this.R('hand'+s,-.05,0,-q*.1);this.curl(s,.35)}} // hands in the jacket pockets
  // ---- seated and riding ----
  p_sit({opts:o}){const t=this.t,l=this.look,y=(o.seat??.45)+.085,H=this.B.hips,k=this.shift.k;H.position.set(0,y,.02);this.R('hips',.10,0,0);this.R('spine',-.14);this.R('chest',-.12,k*.03);this.R('upper',-.05-this.st.slouch);this.R('neck',.06+l.cp*.35,l.cy*.4);this.R('head',.06+l.cp*.6,l.cy*.6);const F=o.floor??0;for(const [s,g] of [['R',1],['L',-1]]){this.foot(s,v3.set(g*(.13+.02*k*g),F+this.len[s].ankle,(o.feet?.[2]??-.40)-(g==this.st.side?.07:0)),-g*.14);this.hand(s,new V3(g*.115,y+.075,-.27-(g>0?.03:0)),new V3(-g*.35,-.25,-1),new V3(0,-1,-.1),new V3(g*.8,-.3,1),.22)}}
  p_drive({lean:a,opts:o}){const l=this.look,y=(o.seat??.30)+.09,H=this.B.hips,h=o.hands??[.17,.72,-.42],r=h[0];H.position.set(0,y,0);this.R('hips',.26);this.R('spine',-.05);this.R('chest',-.06,-a*.04);this.R('upper',-.06);this.R('neck',-.06+l.cp*.3,l.cy*.35);this.R('head',-.04+l.cp*.6,l.cy*.5);const F=o.floor??0;this.foot('R',v3.set(.12,F+.09,o.feet?.[2]??-.60),-.05,.45);this.foot('L',v3.set(-.13,F+.085,(o.feet?.[2]??-.60)+.03),.10,.30);for(const [s,g] of [['R',1],['L',-1]]){const q=-clamp(a,-1.2,1.2),x=C(g>0?.25-q:PI-.25-q)*r,u=S(g>0?.25-q:PI-.25-q)*r;this.hand(s,new V3(x,h[1]+u*.88,h[2]+u*.40),new V3(-g*.35,.35,-1),new V3(-g*.8,-.35,-.35),new V3(g*.7,-1,.2),.85)}}
  p_ride_bike({phase:p,lean:a,opts:o}){const l=this.look,y=(o.seat??.915)+.065,H=this.B.hips,h=o.hands??[.29,1.04,-.62],c=o.feet??[.10,.30,-.18];H.position.set(S(p)*.006,y,.02);this.R('hips',-.42,0,-S(p)*.025);this.R('spine',-.20);this.R('chest',-.16,0,S(p)*.02);this.R('upper',-.06);this.R('neck',.36+l.cp*.3,l.cy*.35);this.R('head',.38+l.cp*.5,l.cy*.6,-a*.4);
    for(const [s,g,q] of [['R',1,p],['L',-1,p+PI]]){const pz=c[2]+S(q)*.17,py=c[1]-C(q)*.17,tilt=-.14-.20*S(q);this.foot(s,v3.set(g*c[0],py+.018+this.len[s].ankle*C(tilt)-.115*S(tilt),pz+.115*C(tilt)),0,tilt);this.hand(s,new V3(g*h[0],h[1]+.012,h[2]),new V3(-g*.12,-.25,-1),new V3(0,-1,.25),new V3(g*.75,-.75,.5),.95)}}
  p_scooter({phase:p,lean:a,opts:o}){const l=this.look,D=o.floor??.13,k=Math.abs(p)>1e-3?1:0,h=o.hands??[.22,.98,-.38],c=S(p),u=k*Math.max(0,C(p)),H=this.B.hips,dn=k*Math.max(0,S(p*.5));H.position.set(-.045*k,D+this.leg*.955-k*.035*(1+c*.3),.03-k*.02);this.R('hips',-.07-k*.10,0,-.03*k);this.R('spine',-.05);this.R('chest',-.05);this.R('upper',-.05);this.R('neck',.08+l.cp*.3,l.cy*.35);this.R('head',.12+l.cp*.5,l.cy*.6,-a*.4);
    this.foot('L',v3.set(-.045,D+this.len.L.ankle,-.13),.22);if(k){const back=(1-C(p))/2,gr=S(p)>0;this.foot('R',v3.set(.13,this.len.R.ankle+(gr?0:.17*Math.sin(PI*(1-back))+.02),mix(-.22,.50,back)),-.05,gr?-.5*ss(.6,1,back):-.35*back)}else this.foot('R',v3.set(.055,D+this.len.R.ankle,.20),-.30);
    for(const [s,g] of [['R',1],['L',-1]])this.hand(s,new V3(g*h[0],h[1]+.012,h[2]),new V3(-g*.1,-.1,-1),new V3(0,-1,.1),new V3(g*.9,-.8,.4),.95)}
  p_paddle({phase:p,opts:o}){const y=(o.seat??.10)+.085,H=this.B.hips,a=-S(p),b=C(p),l=this.look;H.position.set(0,y,0);this.R('hips',.06);this.R('spine',-.10,a*.16);this.R('chest',-.08,a*.22);this.R('upper',-.06,a*.18);this.R('neck',.05,-a*.25);this.R('head',.06+l.cp*.5,-a*.24+l.cy*.4);for(const [s,g] of [['R',1],['L',-1]])this.foot(s,v3.set(g*.14,(o.floor??0)+.10,-.80),-g*.2,.55);
    const P=this.shaft;P.p.set(-b*.04,y+.37,-.38);P.q.setFromEuler(e1.set(0,S(p)*.45,b*.46,'YZX'));for(const [s,g] of [['R',1],['L',-1]])this.hand(s,new V3(g*.30,0,0).applyQuaternion(P.q).add(P.p),new V3(0,-.35,-1),new V3(0,-1,.35),new V3(g*.9,-.7,.3),.95)}
}
const STAND={phone:1,pockets:1,talk:1};
export const people=async()=>Object.keys((await load()).people);
