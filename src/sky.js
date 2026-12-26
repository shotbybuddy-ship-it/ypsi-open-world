// Sky, sun, moon, seasons and weather. Clear air is computed by light scattering (Rayleigh, haze, ozone) into a small table; clouds are drawn over it.
// The same sky lights the world (image based light), colours the haze and sets the exposure, so they always agree.
import * as THREE from 'three'; import {M,U,tex} from './materials.js'; import {ss} from './world.js';
const LAT=42.246*Math.PI/180,c1=new THREE.Color(),c2=new THREE.Color(),MOON=new THREE.Vector3(-.45,.72,.5).normalize(),lerp=(a,b,t)=>a+(b-a)*t;
// leaf: foliage colour, turf: lawn tint
export const SEASONS={summer:{leaf:0x56643a,amt:1,day:172,turf:[.90,1.0,.84]},fall:{leaf:0x8a6538,amt:1,day:298,turf:[1.02,.97,.86]},winter:{leaf:0x6b5a3c,amt:0,day:355,turf:[1.12,.99,.82]},spring:{leaf:0x74834a,amt:1,day:120,turf:[.90,1.03,.82]}};
// ---- clear sky -------------------------------------------------------------------------------------------------------
const RG=6360e3,RT=6440e3,BR=[5.8e-6,13.5e-6,33.1e-6],OZ=[.65e-6,1.881e-6,.085e-6],HR=8000,HM=1300;
const chord=(h,mu)=>{const r=RG+h;return -r*mu+Math.sqrt(Math.max(0,r*r*(mu*mu-1)+RT*RT))}, hits=(h,mu)=>mu<0&&(RG+h)**2*(1-mu*mu)<RG*RG;
function sunT(h,mu,bm,out){if(hits(h,mu)){out[0]=out[1]=out[2]=0;return out}const L=chord(h,mu),n=8;let r=0,m=0,o=0,p=0;for(let i=0;i<n;i++){const q=L*((i+1)/n)**2,t=(p+q)/2,d=q-p;p=q;const y=Math.sqrt((RG+h)**2+t*t+2*t*(RG+h)*mu)-RG;r+=Math.exp(-y/HR)*d;m+=Math.exp(-y/HM)*d;o+=Math.max(0,1-Math.abs(y-25e3)/15e3)*d}for(let k=0;k<3;k++)out[k]=Math.exp(-BR[k]*r-bm*1.1*m-OZ[k]*o);return out}
const LW=32,LH=32,_t=[0,0,0];
function scatter(ev,az,sun,bm,out){const sy=Math.sin(ev),mu=Math.max(-1,Math.min(1,Math.cos(ev)*Math.cos(sun)*Math.cos(az)+sy*Math.sin(sun))),L=chord(2,sy),n=14,pR=.0597*(1+mu*mu),g=.62,pM=.0796*(1-g*g)*(1+mu*mu)*1.5/((2+g*g)*(1+g*g-2*g*mu)**1.5);let r=0,m=0,o=0,p=0;out[0]=out[1]=out[2]=0;
  for(let i=0;i<n;i++){const q=L*((i+1)/n)**2.4,t=(p+q)/2,d=q-p;p=q;const R=Math.sqrt((RG+2)**2+t*t+2*t*(RG+2)*sy),y=R-RG,dr=Math.exp(-y/HR)*d,dm=Math.exp(-y/HM)*d;r+=dr;m+=dm;o+=Math.max(0,1-Math.abs(y-25e3)/15e3)*d;const ms=((RG+2)*Math.sin(sun)+t*mu)/R;sunT(y,ms,bm,_t);
    for(let k=0;k<3;k++){const T=Math.exp(-BR[k]*r-bm*1.1*m-OZ[k]*o),tw=.22*Math.max(0,Math.min(1,(ms+.12)/.3));out[k]+=T*((_t[k]*pR+tw*.055)*BR[k]*dr+(_t[k]*pM+tw*.06)*bm*dm)}}return out}
const FRAG=`precision highp float;varying vec3 vD;uniform sampler2D uLut,uCl;uniform float uCloud,uT,uNightA,uEnv,uRainD,uSnowG,uFogA;uniform vec3 uSun,uSunC,uFogC,uFogS,uOver,uMoon,uGlow,uAmb;
float hh(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
vec3 clear(vec3 d){float e=asin(clamp(d.y,0.,1.))/1.5708;vec2 a=normalize(d.xz+1e-5),b=normalize(uSun.xz+1e-5);float az=acos(clamp(dot(a,b),-1.,1.))/3.14159;return texture2D(uLut,vec2((az*31.+.5)/32.,(sqrt(e)*31.+.5)/32.)).rgb;}
void main(){vec3 d=normalize(vD);float y=max(d.y,0.),mu=dot(d,uSun);vec3 g=vec3(d.x,y,d.z);
 vec3 c=clear(g);float sunUp=smoothstep(-.03,.02,uSun.y);
 // stars and moon
 if(uNightA>.01){vec3 q=d*230.,id=floor(q);float st=step(.9975,hh(id.xy+id.z*17.3))*smoothstep(.42,.0,length(fract(q)-.5))*(.25+.75*hh(id.yz+id.x*3.1));c+=st*uNightA*smoothstep(.05,.5,d.y)*(1.-uCloud)*.10*(1.-uEnv);
  float mm=dot(d,uMoon);float disc=smoothstep(.999985,.999991,mm);c+=uNightA*(vec3(.95,.93,.86)*disc*2.6*(.75+.5*hh(floor(d.xy*900.)))+vec3(.55,.62,.75)*(pow(max(mm,0.),900.)*.05+pow(max(mm,0.),60.)*.006));}
 c+=uGlow*exp(-y*5.)*uNightA;
 // sun disc and the glare around it (left out of the light map: the real sun light covers it)
 float vis=sunUp*(1.-uEnv);float m0=max(mu,0.);vec3 glare=uSunC*(pow(m0,900.)*.22+pow(m0,90.)*.050+pow(m0,12.)*.014);
 float disc=smoothstep(.999985,.9999895,mu);
 float cov=0.;float ov=smoothstep(.60,.95,uCloud);
 if(uCloud>.02&&d.y>0.){vec2 p=g.xz/(y+.10),w=vec2(uT*.0011,uT*.0004);vec2 q=p*.115+w;
  vec3 a=texture2D(uCl,q).rgb,b=texture2D(uCl,q*3.7+vec2(.31,.11)-w*.6).rgb,h=texture2D(uCl,q*11.+.7).rgb;
  float n=a.r+(b.r-.5)*.34+(b.g-.5)*.16+(h.g-.5)*.10;float th=mix(.80,.30,min(uCloud/.72,1.));float den=smoothstep(th,th+.17,n);cov=den*smoothstep(.012,.10,d.y);
  vec2 to=normalize(uSun.xz+1e-4)*.020;float n2=texture2D(uCl,q+to).r+(texture2D(uCl,(q+to)*3.7+vec2(.31,.11)-w*.6).r-.5)*.34;float lit=clamp(.55+(n-(b.g-.5)*.16-(h.g-.5)*.10-n2)*3.4,0.,1.);float core=smoothstep(th+.02,th+.34,n);
  vec3 shade=uAmb*mix(1.10,.74,core);vec3 cc=shade+uSunC*(.105*lit*(1.-core*.55)+.10*pow(m0,8.)*(1.-core))*sunUp;c=mix(c,cc,cov*.94);
  // overcast: a grey stratus sheet, brighter overhead than at the horizon, with only soft structure
  vec2 r=p*.052+w*.7;float s1=texture2D(uCl,r).b,s2=texture2D(uCl,r*2.9+.4).b,s3=texture2D(uCl,p*.23+w).r,s4=texture2D(uCl,p*.61+w*1.2+.2).g;float tx=(s1-.5)*.62+(s2-.5)*.40+(s3-.5)*.20+(s4-.5)*.09;tx*=smoothstep(.0,.22,d.y);
  float grad=(1.+2.*y)/3.;vec3 st=uOver*grad*(1.+tx*mix(.62,.85,uRainD));st*=mix(vec3(.955,.985,1.03),vec3(1.02,1.0,.975),clamp(.5+tx*1.6,0.,1.));st+=uSunC*0.+uOver*pow(m0,7.)*.16*sunUp*(1.-uRainD);c=mix(c,st,ov);cov=max(cov,ov);}
 c+=(glare+uSunC*disc*9.*vis)*sunUp*(1.-cov*.97)*vis;
 // haze layer: the lowest few degrees take exactly the colour the distance fades to
 float hz=exp(-y*mix(mix(15.,8.,ov),1.6,uFogA));float su=max(mu,0.);c=mix(c,uFogC+uFogS*(su*su*su*su*su),hz*.92);
 if(d.y<0.){vec3 gr=(uAmb*1.05+uSunC*max(uSun.y,0.)*.30)*mix(vec3(.155,.145,.128),vec3(.55,.56,.58),uSnowG);c=mix(c,gr,uEnv*smoothstep(0.,-.12,d.y));}
 gl_FragColor=vec4(clamp(c,vec3(0.),vec3(20.)),1.);}`;
export class Atmosphere{
  constructor(scene,renderer){this.scene=scene;this.r=renderer;this.hour=15.6;this.season='fall';this.rain=0;this.snowfall=0;this.cloud=.45;this.fogAmt=0;this.flow=0;this.exposure=1;this.dirty=true;this.cool=0;
    this.lut=new THREE.DataTexture(new Uint16Array(LW*LH*4),LW,LH,THREE.RGBAFormat,THREE.HalfFloatType);this.lut.minFilter=this.lut.magFilter=THREE.LinearFilter;
    const C=()=>({value:new THREE.Color()});this.u={uLut:{value:this.lut},uCl:{value:tex.clouds},uCloud:{value:0},uT:U.uTime,uNightA:{value:0},uEnv:{value:0},uRainD:{value:0},uFogA:{value:0},uSnowG:{value:0},uSun:{value:new THREE.Vector3(0,1,0)},uSunC:C(),uFogC:C(),uFogS:C(),uOver:C(),uMoon:{value:MOON},uGlow:C(),uAmb:C()};
    this.sky=new THREE.Mesh(new THREE.SphereGeometry(1,24,16),new THREE.ShaderMaterial({name:'sky',side:THREE.BackSide,depthWrite:false,fog:false,toneMapped:false,uniforms:this.u,vertexShader:`varying vec3 vD;void main(){vD=position;vec4 p=projectionMatrix*mat4(mat3(viewMatrix))*vec4(position*100.,1.);gl_Position=p.xyww;}`,fragmentShader:FRAG}));
    this.sky.frustumCulled=false;this.sky.renderOrder=50;scene.add(this.sky);
    this.sun=new THREE.DirectionalLight(0xffffff,3);this.sun.castShadow=true;const sh=this.sun.shadow;sh.mapSize.set(3072,3072);sh.camera.near=10;sh.camera.far=420;sh.bias=-.0003;sh.normalBias=.05;sh.autoUpdate=false;this.setShadow(78);scene.add(this.sun,this.sun.target);
    this.hemi=new THREE.HemisphereLight(0x9fb2cc,0x2a251f,0);scene.add(this.hemi);scene.fog=new THREE.FogExp2(0xb8c4cc,.0011);
    this.pm=new THREE.PMREMGenerator(renderer);this.es=new THREE.Scene();this.dir=new THREE.Vector3();this.lightDir=new THREE.Vector3(0,1,0);this.drops()}
  setShadow(r){const c=this.sun.shadow.camera;c.left=c.bottom=-r;c.right=c.top=r;c.updateProjectionMatrix();this.sr=r}
  drops(){const n=8000,p=new Float32Array(n*3);for(let i=0;i<n*3;i++)p[i]=Math.random();const mk=rain=>{const g=new THREE.BufferGeometry(),k=rain?2:1,a=new Float32Array(n*3*k),e=new Float32Array(n*k);for(let i=0;i<n;i++)for(let j=0;j<k;j++){a.set(p.subarray(i*3,i*3+3),(i*k+j)*3);e[i*k+j]=j}g.setAttribute('position',new THREE.BufferAttribute(a,3));g.setAttribute('e',new THREE.BufferAttribute(e,1));
      const m=new THREE.ShaderMaterial({transparent:true,depthWrite:false,fog:false,uniforms:{uTime:U.uTime,uA:{value:0},uC:{value:new THREE.Vector3()},uB:{value:new THREE.Color()}},vertexShader:rain?`attribute float e;uniform float uTime;uniform vec3 uC;varying float vA;void main(){vec3 b=vec3(26.,16.,26.);vec3 p=position*b;p.y-=uTime*(9.5+position.x*3.);p.x-=uTime*1.1;p=mod(p-uC+b*.5,b)-b*.5+uC;p.y+=e*(.20+.20*position.z);p.x+=e*.04;float d=distance(p,uC);vA=(1.-smoothstep(5.,13.,d))*smoothstep(.6,2.,d)*(.5+.5*position.z);gl_Position=projectionMatrix*viewMatrix*vec4(p,1.);}`
       :`attribute float e;uniform float uTime;uniform vec3 uC;varying float vA;void main(){vec3 b=vec3(30.,18.,30.);vec3 p=position*b;p.y-=uTime*(1.1+position.x*.7);p.x+=sin(uTime*.8+position.z*40.)*.5-uTime*.5;p.z+=cos(uTime*.7+position.x*40.)*.4;p=mod(p-uC+b*.5,b)-b*.5+uC;vec4 v=viewMatrix*vec4(p,1.);vA=(1.-smoothstep(8.,15.,-v.z))*smoothstep(.4,1.6,-v.z);gl_Position=projectionMatrix*v;gl_PointSize=clamp((14.+20.*position.y)/-v.z,1.1,7.);}`,
       fragmentShader:rain?`uniform float uA;uniform vec3 uB;varying float vA;void main(){gl_FragColor=vec4(uB,vA*uA*.13);}`:`uniform float uA;uniform vec3 uB;varying float vA;void main(){float d=length(gl_PointCoord-.5);gl_FragColor=vec4(uB,vA*uA*smoothstep(.5,.12,d)*.8);}`});
      const o=rain?new THREE.LineSegments(g,m):new THREE.Points(g,m);o.frustumCulled=false;o.visible=false;o.renderOrder=60;this.scene.add(o);return o};this.rainO=mk(true);this.snowO=mk(false)}
  set(o){Object.assign(this,o);this.dirty=true}
  // moves the clock: flow = game seconds per real second. The sky is rebuilt only when the sun has moved enough to notice.
  advance(dt){this.cool-=dt;if(!this.flow)return;this.hour=(this.hour+dt*this.flow/3600+24)%24;if(this.cool<=0&&Math.abs(this.hour-(this.doneHour??-9))>.035){this.dirty=true;this.cool=.8}}
  table(el,bm){const a=this.lut.image.data,o=[0,0,0],h=THREE.DataUtils.toHalfFloat,K=22;let sum=[0,0,0],w=0;for(let j=0;j<LH;j++)for(let i=0;i<LW;i++){const ev=(j/(LH-1))**2*Math.PI/2;scatter(Math.max(ev,.004),i/(LW-1)*Math.PI,el,bm,o);const k=(j*LW+i)*4;const g_=(o[0]+o[1]+o[2])/3;for(let c=0;c<3;c++){const v=(g_+(o[c]-g_)*.70)*K;a[k+c]=h(Math.min(v,30));sum[c]+=v*Math.sin(ev)*Math.cos(ev)*(j/(LH-1))}w+=Math.sin(ev)*Math.cos(ev)*(j/(LH-1))}
    this.lut.needsUpdate=true;const hz=(az)=>{const q=scatter(.05,az,el,bm,[0,0,0]);return q.map(v=>v*K)};return{avg:sum.map(v=>v/w),side:hz(1.9),front:hz(.0)}}
  apply(){const S=SEASONS[this.season],decl=.4093*Math.sin(6.2832*(S.day-81)/365),dst=S.day>70&&S.day<308?1:0,ha=(this.hour-12.57-dst)*15*Math.PI/180,sinE=Math.sin(LAT)*Math.sin(decl)+Math.cos(LAT)*Math.cos(decl)*Math.cos(ha),el=Math.asin(sinE);let az=Math.acos(Math.max(-1,Math.min(1,(Math.sin(decl)-Math.sin(LAT)*sinE)/(Math.cos(LAT)*Math.cos(el)))));if(ha>0)az=6.2832-az;
    this.dir.set(Math.sin(az)*Math.cos(el),Math.sin(el),-Math.cos(az)*Math.cos(el));const e=Math.sin(el),cl=this.cloud,u=this.u,day=ss(-.10,.14,e),night=1-ss(-.13,.04,e),wetSky=Math.max(this.rain,this.snowfall*.5);this.night=night;this.elev=e;this.doneHour=this.hour;
    const ov=ss(.60,.95,cl),bm=5e-6+7e-6*cl+3e-5*this.fogAmt,T=this.table(el,bm),st=sunT(2,e,bm,[0,0,0]);
    // direct sun: colour from the air it crossed, slightly less orange than theory because cameras balance for it
    const I=6.6,sm=(st[0]+st[1]+st[2])/3,sat=.80;c1.setRGB(...st.map(v=>Math.max(0,sm+(v-sm)*sat)*I));const through=1-.94*ss(.42,.93,cl);u.uSunC.value.copy(c1).multiplyScalar(ss(-.02,.01,e)*(1-.6*ov));
    // overcast luminance follows the sun's height; a rain sky is darker
    const oc=(.055+1.02*Math.pow(Math.max(0,e+.035),.62))*ss(-.11,.05,e)*(1-.30*wetSky);u.uOver.value.setRGB(.985*oc,oc,1.02*oc).add(c2.setRGB(.0125,.0100,.0078).multiplyScalar(night));
    const am=(T.avg[0]+T.avg[1]+T.avg[2])/3,amb=T.avg.map(v=>(am+(v-am)*.75)*1.25);u.uAmb.value.setRGB(lerp(amb[0],oc*.62,Math.max(ov,.35*cl)),lerp(amb[1],oc*.62,Math.max(ov,.35*cl)),lerp(amb[2],oc*.62,Math.max(ov,.35*cl))).add(c2.setRGB(.0045,.0042,.0046).multiplyScalar(night));
    u.uGlow.value.setRGB(.0150,.0118,.0090).multiplyScalar(.5+.8*cl);u.uSun.value.copy(this.dir);u.uCloud.value=cl;u.uNightA.value=night;u.uFogA.value=this.fogAmt;u.uRainD.value=Math.min(1,wetSky);
    const moonlit=e<-.06;this.lightDir.copy(moonlit?MOON:this.dir);if(!moonlit&&this.lightDir.y<.03){this.lightDir.y=.03;this.lightDir.normalize()}this.sun.color.setRGB(1,1,1);if(moonlit){this.sun.color.setRGB(.62,.72,1);this.sun.intensity=.12*(1-.6*cl)}else{const mx=Math.max(c1.r,c1.g,c1.b,1e-4);this.sun.color.setRGB(c1.r/mx,c1.g/mx,c1.b/mx);this.sun.intensity=mx*through*ss(-.02,.03,e)}
    // haze colour = the sky just above the horizon
    const fs=[0,1,2].map(k=>lerp(T.side[k],oc*.40*[.97,1,1.03][k],ov)+[.0125,.0098,.0078][k]*night*(.5+.8*cl)),ff=[0,1,2].map(k=>Math.max(0,T.front[k]-T.side[k])*.75*(1-ov));const gm=(fs[0]+fs[1]+fs[2])/3,gs=.72;const F=this.scene.fog;F.color.setRGB(...fs.map(v=>gm+(v-gm)*gs));F.density=.00052+.00042*cl+.0052*this.fogAmt+this.rain*.0011+this.snowfall*.0024;u.uFogC.value.copy(F.color);u.uFogS.value.setRGB(...ff);U.uFogSun.value.copy(u.uFogS.value);
    U.uNight.value=1-ss(-.03,.13,e)*(1-.22*ss(.6,1,cl));U.uDay.value=day*(1-.45*cl);U.uLeaf.value.set(S.leaf);U.uLeafAmt.value=S.amt;U.uWet.value=this.wetG??(this.rain>0?1:0);U.uRain.value=this.rain;U.uSnow.value=this.snowG??(this.season=='winter'?.85:0);U.uTurf.value.setRGB(...S.turf);u.uSnowG.value=Math.min(1,U.uSnow.value);
    U.uSunD.value.copy(this.dir);U.uSunC.value.copy(this.sun.color).multiplyScalar(moonlit?0:this.sun.intensity);U.uSkyC.value.copy(u.uAmb.value);
    for(const k of ['leaf_oval','leaf_maple'])M[k].visible=S.amt>0;
    const n=U.uNight.value,on=n>.35;this.hemi.intensity=.20*night;M.globe.emissiveIntensity=on?5*n:0;M.headlight.emissiveIntensity=on?3:.12;M.taillight.emissiveIntensity=on?1.1:.06;M.trainglass.emissiveIntensity=on?.28:.03;
    this.rainO.visible=this.rain>0;this.snowO.visible=this.snowfall>0;this.rainO.material.uniforms.uA.value=this.rain;this.snowO.material.uniforms.uA.value=this.snowfall;const b=u.uAmb.value;this.rainO.material.uniforms.uB.value.copy(b).multiplyScalar(1.35).addScalar(.02*night);this.snowO.material.uniforms.uB.value.copy(b).multiplyScalar(1.5).addScalar(.05*night);
    // the eye (or camera) opens up in dull light, but only part of the way: grey days stay grey, nights stay dark
    const lumi=.3*(b.r*.3+b.g*.6+b.b*.1)*1.0+.3*(this.sun.intensity*Math.max(.12,this.lightDir.y)/3.14);this.exposure=Math.min(2.8,1.12/Math.pow(Math.max(lumi,.004)/.36,.50));this.r.toneMappingExposure=this.exposure;
    // light the world from its own sky
    this.es.add(this.sky);u.uEnv.value=1;const env=this.pm.fromScene(this.es,0,1,1000);u.uEnv.value=0;this.scene.add(this.sky);this.scene.environment=env.texture;this.env?.dispose();this.env=env;this.scene.environmentIntensity=.92;this.dirty=false}
  update(cam,focus){if(this.dirty)this.apply();const sh=this.sun.shadow,st=this.sr*2/sh.mapSize.x,L=this.lightDir;
    // follow the player in whole shadow-texel steps so shadows do not crawl; under cloud the faint shadows are refreshed every third frame
    const q=new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0,0,1),L),iq=q.clone().invert(),p=focus.clone().applyQuaternion(iq);this.fr=(this.fr??0)+1;const far=!this.last||this.last.distanceTo(focus)>4;if(far||this.sun.intensity>.8||this.fr%3==0){this.last=focus.clone();p.x=Math.round(p.x/st)*st;p.y=Math.round(p.y/st)*st;p.applyQuaternion(q);this.sun.target.position.copy(p);this.sun.position.copy(p).addScaledVector(L,210);this.sun.target.updateMatrixWorld();sh.needsUpdate=true}
    for(const o of[this.rainO,this.snowO])if(o.visible)o.material.uniforms.uC.value.copy(cam.position)}}
export async function liveWeather(){ // National Weather Service, free and keyless; Willow Run airport (KYIP) sits just east of town
  const r=await fetch('https://api.weather.gov/stations/KYIP/observations/latest',{headers:{Accept:'application/geo+json'}});if(!r.ok)throw 0;const p=(await r.json()).properties,t=(p.textDescription||'').toLowerCase(),has=(...a)=>a.some(k=>t.includes(k));
  return{text:p.textDescription||'',tempF:p.temperature?.value==null?null:Math.round(p.temperature.value*9/5+32),rain:has('rain','drizzle','shower','thunder')&&!has('snow')?(has('light')?.5:1):0,snowfall:has('snow','flurr')?(has('light')?.5:1):0,cloud:has('overcast')?1:has('mostly cloudy','cloudy')?.75:has('partly')?.4:has('rain','snow')?.95:.1,fogAmt:has('fog','mist')?1:0}}
