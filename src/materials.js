// All surfaces. Photographed textures (CC0, see tools/textures.py) plus shader ageing: broad colour drift so tiles never show, splash dirt and damp
// near the ground, water streaks, wet film and puddles, snow with slush and salt, and haze that glows toward the sun. Shared controls live in U.
import * as THREE from 'three'; import {height,BOUNDS} from './world.js';
const V=v=>({value:v});
export const U={uTime:V(0),uSnow:V(0),uWet:V(0),uNight:V(0),uWind:V(.35),uLeaf:V(new THREE.Color(.33,.46,.16)),uLeafAmt:V(1),uDay:V(1),uEye:V(new THREE.Vector3()),
  uRain:V(0),uSunD:V(new THREE.Vector3(0,1,0)),uSunC:V(new THREE.Color(0,0,0)),uFogSun:V(new THREE.Color(0,0,0)),uSkyC:V(new THREE.Color(.5,.5,.5)),uTurf:V(new THREE.Color(1,1,1)),uMacro:V(null),uGround:V(null),uGB:V(new THREE.Vector4(0,0,0,0))};
export const tex={}; const loader=new THREE.TextureLoader(); let maxA=8;
const COL=['brick','brickpaint','stone','asphalt','concrete','paver','grass','gravel','shingle','siding','wood','bark','stucco','block','metalroof','rust','dirt','membrane','glassbrick'];
export async function loadTextures(renderer,onOne){
  maxA=Math.min(8,renderer.capabilities.getMaxAnisotropy());
  const all=[...COL,...COL.map(n=>n+'_n'),'leaf_oval','leaf_maple','leaf_spruce','water_n','macro','clouds','decal'];
  await Promise.all(all.map(async n=>{const t=await loader.loadAsync(`assets/tex/${n}.webp`),leaf=n.startsWith('leaf')||n=='decal';t.wrapS=t.wrapT=leaf?THREE.ClampToEdgeWrapping:THREE.RepeatWrapping;t.anisotropy=maxA;if(COL.includes(n)||leaf)t.colorSpace=THREE.SRGBColorSpace;if(n.startsWith('leaf'))t.flipY=false;tex[n]=t;onOne?.()}));U.uMacro.value=tex.macro}
// ground height as a texture, so any wall knows how far it is above the pavement
function groundTex(){const w=Math.max(1,Math.round((BOUNDS.x1-BOUNDS.x0)/4)),h=Math.max(1,Math.round((BOUNDS.z1-BOUNDS.z0)/4)),a=new Uint16Array(w*h);let k=0;for(let j=0;j<h;j++)for(let i=0;i<w;i++)a[k++]=THREE.DataUtils.toHalfFloat(height(BOUNDS.x0+(i+.5)*4,BOUNDS.z0+(j+.5)*4)||0);
  const t=new THREE.DataTexture(a,w,h,THREE.RedFormat,THREE.HalfFloatType);t.minFilter=t.magFilter=THREE.LinearFilter;t.needsUpdate=true;U.uGround.value=t;U.uGB.value.set(BOUNDS.x0,BOUNDS.z0,1/(w*4),1/(h*4))}
export const ALL=[];
const COMMON=`varying vec3 vWP;varying vec3 vLP;varying float vGH;uniform float uTime,uSnow,uWet,uNight,uDay,uLeafAmt,uRain;uniform vec3 uLeaf,uSunD,uSunC,uFogSun,uSkyC,uTurf;uniform sampler2D uMacro;
float h21(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float vnz(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h21(i),h21(i+vec2(1,0)),f.x),mix(h21(i+vec2(0,1)),h21(i+vec2(1,1)),f.x),f.y);}
vec3 mac(vec2 p){return texture2D(uMacro,p).rgb;}
float rmap=.5;`;
// two overlapping copies of the photo at different scale and angle, swapped by a slow mask: loose ground never repeats visibly
const LOOSE=(s,k=.61)=>({map:`vec2 uA=vMapUv*${s.toFixed(3)},uB=mat2(.788,-.616,.616,.788)*vMapUv*${(s*k).toFixed(3)}+.37;float lw=smoothstep(.40,.60,mac(vWP.xz*.083).g*.7+mac(vWP.xz*.31).r*.3);vec4 sampledDiffuseColor=mix(texture2D(map,uA),texture2D(map,uB),lw);diffuseColor*=sampledDiffuseColor;`,
  nrm:`vec3 nA=texture2D(normalMap,uA).xyz,nB=texture2D(normalMap,uB).xyz;nB.xy=mat2(.788,.616,-.616,.788)*(nB.xy-.5)+.5;vec3 nt=mix(nA,nB,lw);`});
// (the original include line stays, switched off, so modules that add their own layer after it still work)
const HIT=`#ifdef USE_NORMALMAP_TANGENTSPACE\n{@@ rmap=nt.z;vec2 q=(nt.xy*2.-1.)*normalScale;normal=normalize(tbn*vec3(q,sqrt(max(.04,1.-dot(q,q)))));}\n#undef USE_NORMALMAP_TANGENTSPACE\n#endif\n#include <normal_fragment_maps>`;
// kind: 'wall' upright and weathered, 'ground' flat, 'local' small or moving things (pattern sticks to the object), '' none
function patch(m,p={}){
  const {snow=1,wet=.5,extraV='',extraVBody='',extraF='',body='',pre='',end='',ground=false,kind=ground?'ground':'local',grime=1,loose=0,looseK=.61,puddle=ground?1:0,macro=1,salt=0,peel=null,spots=1}=p,L=loose?LOOSE(loose,looseK):null,f=v=>Number(v).toFixed(3);
  m.onBeforeCompile=s=>{Object.assign(s.uniforms,U);if(m.userData.u)Object.assign(s.uniforms,m.userData.u);
    s.vertexShader=s.vertexShader.replace('#include <common>',`#include <common>\nvarying vec3 vWP;varying vec3 vLP;varying float vGH;uniform float uTime,uWind;uniform highp sampler2D uGround;uniform vec4 uGB;${extraV}`)
     .replace('#include <begin_vertex>',`#include <begin_vertex>\n${extraVBody}`)
     .replace('#include <project_vertex>',`#include <project_vertex>\n{vec4 q=vec4(transformed,1.);vLP=position;\n#ifdef USE_INSTANCING\nq=instanceMatrix*q;\n#endif\nvWP=(modelMatrix*q).xyz;vGH=vWP.y-textureLod(uGround,(vWP.xz-uGB.xy)*uGB.zw,0.).r;}`);
    let F=s.fragmentShader.replace('#include <common>',`#include <common>\n${COMMON}`).replace('#include <envmap_physical_pars_fragment>','#include <envmap_physical_pars_fragment>\n'+extraF);
    if(L)F=F.replace('#include <map_fragment>',`#ifdef USE_MAP\n${L.map}\n#endif`);
    if(pre)F=F.replace('#include <alphatest_fragment>',pre);
    F=F.replace('#include <normal_fragment_maps>',HIT.replace('@@',L?L.nrm:'vec3 nt=texture2D(normalMap,vNormalMapUv).xyz;'));
    const age=kind=='wall'?`{vec3 T=normalize(vec3(gN.z,0.,-gN.x)+1e-5);float a=dot(vWP,T),up=abs(gN.y);vec2 w=up>.7?vWP.xz:vec2(a+gN.x*17.,vWP.y);
       vec3 m1=mac(w*.0173+.13),m2=mac(w*vec2(.143,.091)+.41);float run=mac(vec2(a*.113+gN.z*.31,vWP.y*.031)).b*.7+mac(vec2(a*.047,vWP.y*.013)).g*.3;float b=(m1.r-.5),c=(m2.g-.5);
       diffuseColor.rgb*=1.+${f(macro)}*(b*.62+c*.34);diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(1.07,.99,.88),clamp(b*2.2+.3,0.,1.)*${f(macro)});
       float st=smoothstep(.50,.78,run+b*.45)*(1.-up);diffuseColor.rgb*=1.-st*${f(.20*grime)};rmap=mix(rmap,.62,st*.5);
       float rag=(m2.r-.5)*1.5+c*.9,low=(1.-smoothstep(0.,.62+rag*.8,vGH))*step(-3.,vGH),dmp=(1.-smoothstep(.4,2.6+rag*3.,vGH))*(1.-up);
       diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(.60,.55,.47)+vec3(.010,.009,.007),clamp(low,0.,1.)*${f(.62*grime)});diffuseColor.rgb*=1.-clamp(dmp,0.,1.)*${f(.17*grime)};
       ${peel?`{float pk=mac(w*.61).g*.5+mac(w*vec2(2.1,2.7)+.3).r*.35+m1.g*.45+low*.10;float ch=smoothstep(.93,.955,pk),ed=smoothstep(.90,.93,pk)*(1.-ch);diffuseColor.rgb=mix(diffuseColor.rgb*(1.-.25*ed),vec3(${peel})*(.7+.6*m2.g),ch);rmap=mix(rmap,.72,ch);}`:''}}`
     :kind=='ground'?`{vec3 m1=mac(vWP.xz*.0117+.21),m2=mac(vWP.xz*.071),m3=mac(vWP.xz*.43);float b=m1.r-.5,c=m2.g-.5;diffuseColor.rgb*=1.+${f(macro)}*(b*.66+c*.44+(m3.g-.5)*.22);diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(1.05,1.,.92),clamp(.5+c*2.5,0.,1.)*${f(macro)});
       ${spots?`float spot=smoothstep(.70,.80,m3.r*.62+m2.r*.40);diffuseColor.rgb*=1.-spot*${f(.22*grime)};`:''}}`
     :kind=='local'?`{vec2 q=vec2(vLP.x+vLP.z*.83,vLP.y+vLP.z*.21);vec3 m2=mac(q*.37),m3=mac(q*1.7);float d=(m2.r-.5)*.36+(m3.g-.5)*.26;diffuseColor.rgb*=1.+d*${f(macro)};rmap+=d*.35;float up=max(gN.y,0.);diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*.72+vec3(.018,.016,.013),clamp(up*.35+smoothstep(.5,.75,m2.g)*.30,0.,1.)*${f(grime)}*.7);}`:'';
    F=F.replace('#include <lights_physical_fragment>',`vec3 wn=inverseTransformDirection(normal,viewMatrix),gN=inverseTransformDirection(nonPerturbedNormal,viewMatrix);\n${age}\n${body}\nroughnessFactor=clamp(roughnessFactor*(.55+rmap*.9),.03,1.);
      {vec3 s1=mac(vWP.xz*.27),s2=mac(vWP.xz*1.31);float n=s1.g*.6+s2.g*.4;
       ${puddle?`float pd=smoothstep(.63,.70,vnz(vWP.xz*.27)*.66+vnz(vWP.xz*1.1+7.)*.24+s1.r*.14)*smoothstep(.90,.985,gN.y)*uWet*${f(puddle)}*(1.-smoothstep(.1,.5,uSnow));`:'float pd=0.;'}
       float w=uWet*clamp(gN.y*.9+.42,${kind=='wall'?'.18':'0.'},1.);diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*diffuseColor.rgb*.55+diffuseColor.rgb*.36,w*${f(Math.min(1,wet*1.7))});roughnessFactor=mix(roughnessFactor,min(roughnessFactor,.40),w*${f(Math.min(1,wet*1.6))});
       if(pd>0.){vec2 rp=vec2(0.);if(uRain>0.){for(int i=0;i<2;i++){vec2 c=vWP.xz*(5.+float(i)*2.3)+float(i)*7.7,id=floor(c);float k=h21(id+float(i)),t=fract(uTime*.9+k);vec2 o=fract(c)-.5-(vec2(h21(id+3.1),h21(id+5.7))-.5)*.5;float r=length(o);rp+=o/max(r,.02)*sin((r-t*.45)*42.)*smoothstep(.07,.0,abs(r-t*.45))*(1.-t);}}
         normal=normalize(mix(normal,normalize((viewMatrix*vec4(rp.x*.18*uRain,1.,rp.y*.18*uRain,0.)).xyz),pd));roughnessFactor=mix(roughnessFactor,.045,pd);diffuseColor.rgb*=1.-pd*.45;}
       ${snow>0?`if(uSnow>0.){float lie=smoothstep(.34,.70,gN.y+(wn.y-gN.y)*.45+(n-.5)*.5);float amt=uSnow*1.45-.18-n*.55;float sn=lie*smoothstep(0.,.22,amt)*${f(snow)};${kind=='wall'?'sn=max(sn,(1.-smoothstep(.04,.26,vGH+(n-.5)*.12))*step(-.6,vGH)*.8*uSnow);':''}
         ${salt?`float tr=smoothstep(.44,.60,s1.r*.6+mac(vWP.xz*.035).g*.4);diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.44,.44,.43),uSnow*(.22+.28*s1.r)*${f(salt)});vec3 slush=mix(vec3(.30,.29,.28),vec3(.62,.63,.65),n);diffuseColor.rgb=mix(diffuseColor.rgb,slush,sn*(1.-tr)*.75);roughnessFactor=mix(roughnessFactor,.38,sn*(1.-tr)*.6);sn*=tr;`:''}
         sn=clamp(sn,0.,1.);diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.78,.80,.83)*(.80+.34*s1.g)*(.93+.14*s2.r),sn);roughnessFactor=mix(roughnessFactor,.88,sn);normal=normalize(mix(normal,nonPerturbedNormal,sn*.8));metalnessFactor*=1.-sn;}`:''}}
      #include <lights_physical_fragment>`);
    // wet ground mirrors house fronts and trees near the horizon, not bare sky
    const low=kind=='ground'?'if(uWet>0.){vec3 R=reflect(normalize(vWP-cameraPosition),inverseTransformDirection(normal,viewMatrix));reflectedLight.indirectSpecular*=mix(1.,mix(.34,1.,smoothstep(.08,.42,R.y+(mac(vec2(atan(R.z,R.x)*.6,.2)).g-.5)*.3)),uWet);}':'';
    if(end||low)F=F.replace('#include <lights_fragment_end>','#include <lights_fragment_end>\n'+low+end);
    // haze: brighter and warmer toward the sun. Values are capped so a bright glint can never turn into a broken block of pixels.
    s.fragmentShader=F.replace('#include <opaque_fragment>','#include <opaque_fragment>\ngl_FragColor.rgb=min(max(gl_FragColor.rgb,vec3(0.)),vec3(24.));').replace('#include <fog_fragment>',`#ifdef USE_FOG\n{vec3 fr=vWP-cameraPosition;float fl=length(fr);float ff=1.-exp(-fogDensity*fogDensity*fl*fl);float su=max(dot(fr/fl,uSunD),0.);gl_FragColor.rgb=mix(gl_FragColor.rgb,fogColor+uFogSun*(su*su*su*su*su),ff);}\n#endif`)};
  m.customProgramCacheKey=()=>'y3'+m.name+JSON.stringify(p); ALL.push(m); const c0=m.clone; m.clone=function(){const c=c0.call(this);c.name=this.name;c.userData={...this.userData};return patch(c,p)}; return m}
const std=(name,o,p)=>{const m=new THREE.MeshStandardMaterial({vertexColors:true,roughness:.9,...o});m.name=name;return patch(m,p)};
const tx=(n,s=1)=>({map:tex[n],normalMap:tex[n+'_n'],normalScale:new THREE.Vector2(s,s)});
// the room behind each pane: a ray traced into a small box. Blinds, shades and curtains hang just inside (vertex colour r = seed picks them).
const ROOM=`
// a shop: ceiling light panels, side and back shelving, a display by the glass and racks further in, all with true parallax
vec3 shopRoom(vec2 p0,vec3 v,vec3 sky){vec3 sz=vec3(6.4,3.3,8.5);float ci=floor(p0.x/sz.x);vec2 f=vec2(p0.x-ci*sz.x,clamp(p0.y,.02,sz.y-.02));float r1=h21(vec2(ci,4.7)),r2=h21(vec2(ci,9.1)),r3=h21(vec2(ci,2.9));
 float tx=((v.x>0.?sz.x:0.)-f.x)/(abs(v.x)<1e-4?1e-4:v.x),ty=((v.y>0.?sz.y:0.)-f.y)/(abs(v.y)<1e-4?1e-4:v.y),tz=sz.z/v.z;float t=min(tx,min(ty,tz));vec3 h=vec3(f,0.)+v*t;
 float open=mix(step(.08,r1),step(.52,r1),uNight);vec3 warm=mix(vec3(1.,.80,.56),vec3(.93,.98,1.),step(.45,r2));vec3 wall=mix(vec3(.40,.37,.31),mix(vec3(.30,.33,.33),vec3(.31,.265,.215),step(.6,r3)),step(.35,r3)),c;float em=0.;
 if(t==ty){if(v.y>0.){c=vec3(.42);vec2 q=fract(vec2(h.x/2.13,h.z/2.4+.3))-.5;em=step(abs(q.x),.14)*step(abs(q.y),.25);}else{vec2 q=floor(h.xz/.4);c=mix(vec3(.21,.18,.15),vec3(.27,.26,.24),r2)*(.85+.3*mod(q.x+q.y,2.)*step(.5,r3));}}
 else{float u=t==tz?h.x:h.z+20.,y=h.y;c=wall;float sh=step(.15,y)*step(y,1.95+.3*r2);float row=y/.38,rf=fract(row);float w=.09+.10*h21(vec2(floor(row),ci));float id=floor(u/w);float it=h21(vec2(id,floor(row)+ci*7.));vec3 g=mix(vec3(.10,.09,.08),mix(vec3(.30,.27,.22),mix(vec3(.30*it+.05),vec3(it*.36,h21(vec2(it,1.))*.24+.04,h21(vec2(it,2.))*.20+.04),.55),.60),step(rf,.35+.5*it)*step(.10,fract(u/w)));g=mix(g,vec3(.17,.14,.11),step(.90,rf));c=mix(c,g,sh*step(fract(u/2.7),.88));if(y>2.1)c=mix(c,vec3(.24,.22,.18),step(abs(fract(u/2.1)-.5),.27)*step(y,2.75)*step(.5,r1));}
 vec3 at=h;for(int i=1;i>=0;i--){float z0=i==0?.75:3.4,tt=z0/v.z;if(tt>=t)continue;vec2 q=f+v.xy*tt;float w=i==0?.42:.75,id=floor(q.x/w),k=h21(vec2(id+ci*3.,float(i)*5.+1.));float top=i==0?(.45+.75*k)*step(.28,k):(1.25+.3*k)*step(.35,k);float a=abs(fract(q.x/w)-.5)*2.;top*=i==0?1.-.35*a*a:1.;if(q.y<top&&a<.93){float n=vnz(q*vec2(9.,13.)+id*3.7)*.6+vnz(q*vec2(31.,37.)+id)*.4;c=mix(vec3(.12,.108,.095),mix(vec3(.22,.20,.17),vec3(.26*k+.04,.17*fract(k*7.)+.06,.16*fract(k*13.)+.06),.45),step(.45,fract(k*19.)))*(.45+1.0*n);at=vec3(q,z0);em=0.;}}
 float lg=exp(-abs(at.y-2.4)*.12)*(.55+.45*smoothstep(0.,3.,at.z));vec3 e=c*warm*(open*mix(.115,.20,uNight)+.012*uNight)*lg*1.5+warm*em*open*mix(.55,.95,uNight);e+=c*sky*.30*exp(-at.z*.75);return e;}
vec3 room(vec3 wp,vec3 N,vec3 T,vec3 V,float seed,float litp,float shop){vec3 v=vec3(dot(V,T),V.y,max(-dot(V,N),.02));
 if(shop>.5)return shopRoom(vec2(dot(wp,T),vGH+.02),v,uSkyC);
 vec3 sz=vec3(3.3,3.35,4.);vec2 p=vec2(dot(wp,T)+seed*37.,wp.y-.55);
 vec2 cell=floor(p/sz.xy),f=p-cell*sz.xy;float sq=floor(seed*255.+.5),r1=h21(cell+floor(seed*91.+.013)),r2=h21(cell*1.7+3.1+seed),k=h21(vec2(sq*.137,2.3)),k2=h21(vec2(sq*.071,8.9));
 float tx=((v.x>0.?sz.x:0.)-f.x)/(abs(v.x)<1e-4?1e-4:v.x),ty=((v.y>0.?sz.y:0.)-f.y)/(abs(v.y)<1e-4?1e-4:v.y),tz=sz.z/v.z;float t=min(tx,min(ty,tz));vec3 h=vec3(f,0.)+v*t;
 vec3 wall=mix(vec3(.52,.48,.41),mix(vec3(.42,.46,.47),vec3(.50,.43,.38),r2),r1),c;
 if(t==tz){c=wall;float u=h.x/sz.x,y=h.y;c=mix(c,vec3(.16,.12,.09),step(y,.9+.5*r2)*step(.15+.2*r1,u)*step(u,.75+.2*r2));c=mix(c,vec3(.45,.42,.36),step(1.45,y)*step(y,2.05)*step(.35,u)*step(u,.58)*.6);}
 else if(t==ty)c=v.y>0.?vec3(.62):mix(vec3(.22,.15,.10),vec3(.26,.23,.20),r2);else c=wall*.8;
 float depth=h.z/sz.z;vec3 lp=vec3(sz.x*.5,sz.y-.35,sz.z*.45);float ld=length(h-lp);float on=step(h21(vec2(sq*.19,5.5)),litp);
 vec3 warm=mix(vec3(1.,.64,.34),vec3(1.,.84,.62),r2);
 vec3 lamp=warm*on*(1.5/(1.+.6*ld*ld)+.16)*mix(.09,.42,uNight);vec3 e=c*lamp;if(v.y>0.&&t==ty)e+=warm*on*smoothstep(.26,.10,length(h.xz-lp.xz))*mix(.3,1.2,uNight);
 e+=c*uSkyC*.16*exp(-depth*3.);
 // window coverings: slatted blind, roller shade pulled part way, or curtains. Lit by the sky from outside and by the lamp from behind
 float cov=0.;vec3 cc=vec3(.60,.57,.50);float fy=f.y/sz.y;vec2 q=vec2(dot(wp,T),wp.y);
 if(k<.24){float fw=fwidth(q.y/.052);float sl=smoothstep(.10,.32,abs(fract(q.y/.052)-.5)+.05);cov=mix(sl,.80,clamp(fw*1.6,0.,1.))*step(.34*k2*step(.4,k2),fy);cc=mix(vec3(.55,.53,.48),vec3(.38,.33,.26),step(.75,k2))*(.86+.14*sl);}
 else if(k<.44){cov=.97*smoothstep(-.004,.004,fy-(.30+.42*k2));cc=mix(vec3(.54,.50,.42),vec3(.43,.40,.36),k2);}
 else if(k<.64){float fd=.5+.5*sin(q.x*46.+3.*sin(q.x*7.+seed*40.)+.8*sin(q.y*1.3));cov=mix(.72,.94,fd);cc=mix(vec3(.52,.50,.46),mix(vec3(.34,.29,.24),vec3(.30,.34,.36),step(.5,fract(k2*7.))),step(.55,k2))*(.62+.38*fd);}
 vec3 cl=cc*(uSkyC*.40+warm*on*mix(.02,.22,uNight)*(.55+.45*smoothstep(1.8,.2,length(f-vec2(sz.x*.5,sz.y*.62)))));
 return mix(e,cl,cov);}`;
// what a window reflects: the real sky above a guessed roofline, dull street below it
const REFL=`vec3 streetRefl(vec3 R,vec3 wp,float ro){
#if defined(USE_ENVMAP)&&defined(ENVMAP_TYPE_CUBE_UV)
 vec3 sky=textureCubeUV(envMap,envMapRotation*vec3(R.x,max(R.y,.02),R.z),ro).rgb*envMapIntensity,top=textureCubeUV(envMap,vec3(0.,1.,0.),1.).rgb*envMapIntensity;
#else
 vec3 sky=uSkyC,top=uSkyC;
#endif
 // the far side of the street as a row of plain fronts with windows, and gaps where sky or trees show
 float az=atan(R.z,R.x)*3.4+dot(wp.xz,vec2(.043,.035)),bi=floor(az*1.7),bf=fract(az*1.7);float n=h21(vec2(bi,3.1)),n1=h21(vec2(bi,7.7));vec3 m2=mac(vec2(az*.55,R.y*.9));float roof=n>.80?.05+m2.g*.22:.17+n*.34;float b=1.-smoothstep(roof-.010-ro*.3,roof+.010+ro*.3,R.y);
 float win=step(.22,fract(bf*4.))*step(fract(bf*4.),.70)*step(.30,fract(R.y*9.))*step(fract(R.y*9.),.80)*step(n,.8)*step(.03,R.y);
 vec3 st=top*mix(mix(vec3(.16,.115,.09),vec3(.22,.205,.18),n1)*(.7+.6*m2.r),vec3(.05,.055,.06),win*.8);if(R.y<0.)st=top*vec3(.15,.147,.14)*(.8+.4*m2.r);
 return mix(sky,st,b);}`;
export const M={};
// decal atlas: 4 x 4 cells. decalUV('oil') -> [u0,v0,u1,v1] (v up)
export const DECALS=['oil','stain','rustrun','waterrun','crack','crackweb','tarseal','patch','leaves','weeds','moss','gum','paper','salt','tiremark','peel'];
export const decalUV=n=>{const i=Math.max(0,DECALS.indexOf(n)),c=i%4,r=i>>2,e=.004;return[c/4+e,1-(r+1)/4+e,(c+1)/4-e,1-r/4-e]};
export function makeMaterials(){
  groundTex(); const s={side:THREE.DoubleSide},wall={kind:'wall'};
  M.brick=std('brick',{...tx('brick',1.05),roughness:.93},wall); M.brickpaint=std('brickpaint',{...tx('brickpaint',1),roughness:.80},{...wall,peel:'.20,.115,.085'}); M.stone=std('stone',{...tx('stone',1.1),roughness:.92},wall);
  M.stucco=std('stucco',{...tx('stucco',.9),roughness:.92},wall); M.block=std('block',{...tx('block',1),roughness:.93},wall); M.siding=std('siding',{...tx('siding',.9),roughness:.68},{...wall,macro:.62,grime:.8,peel:'.21,.185,.155'}); M['siding.paint']=M.siding;
  M.wood=std('wood',{...tx('wood',1),roughness:.86},{...wall,macro:.8}); M.rust=std('rust',{...tx('rust',1),roughness:.88},{...wall,macro:.8});
  M.concrete=std('concrete',{...tx('concrete',.9),roughness:.90},{ground:true,salt:.7}); M.paver=std('paver',{...tx('paver',1.1),roughness:.88},{ground:true,salt:.5}); M.asphalt=std('asphalt',{...tx('asphalt',.9),roughness:.92},{ground:true,wet:.6,snow:.9,salt:1,loose:4}); M.gravel=std('gravel',{...tx('gravel',1.1),roughness:.97},{kind:'ground',loose:1.3});
  M.dirt=std('dirt',{...tx('dirt',1),roughness:.98},{kind:'ground',loose:1,wet:.7,puddle:.8}); M.shingle=std('shingle',{...tx('shingle',1.2),roughness:.96},{...wall,macro:1.1,grime:.9}); M.membrane=std('membrane',{...tx('membrane',1),roughness:.94},{kind:'ground',puddle:.8,macro:.8}); M.metalroof=std('metalroof',{...tx('metalroof',1),roughness:.52,metalness:.35},{...wall,grime:.7});
  M.bark=std('bark',{...tx('bark',1.2),roughness:.97},{kind:'wall',snow:.5,grime:.4,macro:.7}); M.glassbrick=std('glassbrick',{...tx('glassbrick',1),roughness:.55},{kind:'wall',macro:.3,grime:.6});
  M.trim=std('trim',{roughness:.66,color:0xe2dfd8},{macro:1.25,grime:1.3}); M.door=std('door',{roughness:.55}); M.metal=std('metal',{roughness:.50,metalness:.45},{snow:.7}); M.tar=std('tar',{roughness:.96,color:0x6b6b6d},{kind:'ground',puddle:.8}); M.cloth=std('cloth',{roughness:.94,...s},{snow:.5}); M.black=std('black',{roughness:.62},{snow:0}); M.tire=std('tire',{roughness:.92},{snow:0,macro:1.6});
  // car paint: clear on top, film of road dust (salt in winter) low down
  const dust=k=>`{float lo=1.-smoothstep(.18,1.05,vLP.y);vec3 m=mac(vec2(vLP.x+vLP.z,vLP.y)*.9);float d=clamp(lo*(.35+.9*m.r)+smoothstep(.58,.8,m.g)*.10+max(gN.y,0.)*.10,0.,1.)*${k.toFixed(2)};diffuseColor.rgb=mix(diffuseColor.rgb,mix(vec3(.20,.18,.155),vec3(.46,.46,.45),step(.05,uSnow)*.7),d*mix(.42,.72,step(.05,uSnow)));roughnessFactor=mix(roughnessFactor,.8,d*.8);metalnessFactor*=1.-d;}`;
  M.paint=std('paint',{roughness:.27,metalness:.22},{snow:.75,macro:.15,grime:.2,body:dust(1)}); M.train=std('train',{roughness:.44,metalness:.30},{snow:.5,macro:.5,grime:.8,body:dust(1.2)});
  const refl=`#ifdef USE_ENVMAP\n{vec3 Vw=normalize(vWP-cameraPosition),R=reflect(Vw,wn);float F=.045+.955*pow(1.-clamp(-dot(wn,Vw),0.,1.),5.);reflectedLight.indirectSpecular=streetRefl(R,vWP,.02)*F*1.25;}\n#endif`;
  M.carglass=std('carglass',{roughness:.05,metalness:0,color:0x23292a},{snow:.25,macro:.1,grime:.12,extraF:REFL,end:refl,body:dust(.45)}); M.trainglass=std('trainglass',{roughness:.06,metalness:0,color:0x15191c,emissive:0xffd9a0,emissiveIntensity:0},{snow:0,macro:.1,grime:.1,extraF:REFL,end:refl});
  M.glass=std('glass',{roughness:.05,metalness:0,color:0xffffff},{snow:0,wet:0,kind:'',extraF:ROOM+REFL,body:`vec3 Vw=normalize(vWP-cameraPosition),GN=normalize(floor(gN*512.+.5)/512.);if(dot(GN,Vw)>0.)GN=-GN;vec3 GT=normalize(cross(vec3(0.,1.,0.),GN)+1e-5);float shop=step(.5,vColor.b),sd=floor(vColor.r*255.+.5)/255.;
     {float litp=mix(.08,vColor.g,uNight);vec3 rc=room(vWP,GN,GT,Vw,sd,litp,shop);diffuseColor.rgb=vec3(.006);
     // old panes are never flat: each one tilts a little and ripples
     vec2 wv=mac(vec2(dot(vWP,GT),vWP.y)*mix(.42,.10,shop)+sd*7.).rg-.5;vec2 tl=vec2(h21(vec2(sd,1.7)),h21(vec2(sd,4.1)))-.5;vec3 wN=normalize(GN+GT*(wv.x*.05+tl.x*.022)+vec3(0.,1.,0.)*(wv.y*.05+tl.y*.022));vec3 R=reflect(Vw,wN);float ca=clamp(-dot(GN,Vw),0.,1.),F=.075+.925*pow(1.-ca,5.);
     vec3 df=mac(vec2(dot(vWP,GT)*.6,vWP.y*.23)+sd);float film=.05+.13*smoothstep(.45,.75,df.b);totalEmissiveRadiance+=rc*(1.-F)*(1.-film)*.82+streetRefl(R,vWP,.015)*F+uSkyC*vec3(.22,.21,.19)*film*.35;}`,end:'reflectedLight.indirectSpecular=vec3(0.);reflectedLight.indirectDiffuse=vec3(0.);'});
  const glow=(n,c,e)=>std(n,{color:c,emissive:e,emissiveIntensity:0,roughness:.35},{snow:0,macro:.1,grime:.2});
  M.globe=glow('globe',0xd9d5ca,0xffc27e); M.headlight=glow('headlight',0xc4c9cb,0xfff1d8); M.taillight=glow('taillight',0x6e1212,0xff1a10); M.siglight=glow('siglight',0x3a0b0b,0xff1505); M.flame=std('flame',{color:0xffdf9a,emissive:0xffa53a,emissiveIntensity:2.2},{snow:0,kind:''});
  for(const n of ['leaf_oval','leaf_maple','leaf_spruce']){const m=new THREE.MeshStandardMaterial({map:tex[n],vertexColors:true,roughness:.78,side:THREE.DoubleSide,alphaTest:.42,alphaToCoverage:true});m.name=n;const ev=n=='leaf_spruce';
    M[n]=patch(m,{snow:.55,wet:.2,kind:'',extraVBody:`{vec3 wp0=transformed;\n#ifdef USE_INSTANCING\nwp0=(instanceMatrix*vec4(transformed,1.)).xyz;\n#endif\nfloat a=uTime*1.3+wp0.x*.21+wp0.z*.17;float k=uWind*.12*clamp(position.y*.12,0.,1.);transformed+=vec3(sin(a)+.5*sin(a*2.7+wp0.y),.35*sin(a*1.9),cos(a*.9)+.5*sin(a*3.1+wp0.x))*k;}`,
      // keep leaf coverage when the picture shrinks with distance, otherwise far trees go bald
      pre:`{vec2 dx=dFdx(vMapUv*768.),dy=dFdy(vMapUv*768.);diffuseColor.a*=1.+max(.5*log2(max(dot(dx,dx),dot(dy,dy))),0.)*.28;}\n#include <alphatest_fragment>`,
      body:`if(distance(vWP,cameraPosition)<1.9)discard;{vec3 t1=mac(vWP.xz*.0131+.3),t2=mac(vWP.xz*.11+vWP.y*.07);vec3 lc=${ev?'vec3(.16,.21,.13)':'uLeaf'};lc*=mix(vec3(.74,.80,.86),vec3(1.26,1.14,.92),clamp(t1.r*1.6-.3,0.,1.))*(.78+.44*t2.g);diffuseColor.rgb*=lc*1.9;vec3 up=normalize((viewMatrix*vec4(0.,1.,0.,0.)).xyz);normal=normalize(normalize(vNormal)+up*.45);float back=pow(max(dot(normalize(vWP-cameraPosition),uSunD),0.),3.);totalEmissiveRadiance+=diffuseColor.rgb*(uSunC*back*.16+uSkyC*.03);}`})}
  const turf=`diffuseColor.rgb*=uTurf;`;
  M.grass=std('ground',{...tx('grass',.8),roughness:.97},{kind:'ground',macro:.55,grime:.3,wet:.35,loose:1.6,puddle:.25,body:`{vec3 a=mac(vWP.xz*.0061),b=mac(vWP.xz*.037),c=mac(vWP.xz*.19);float dry=smoothstep(.46,.66,a.r*.45+b.g*.35+c.r*.20);float L=dot(diffuseColor.rgb,vec3(.3,.6,.1));diffuseColor.rgb=mix(diffuseColor.rgb*vec3(.90,.98,.90),L*vec3(1.42,1.20,.80),dry*.62);float bare=smoothstep(.60,.70,b.r*.55+c.g*.45);diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.155,.125,.09)*(.7+.6*c.r),bare*.55);${turf}}`});
  M.field=std('field',{...tx('grass',.6),roughness:.95},{kind:'ground',macro:.6,grime:.2,wet:.3,loose:1.6,puddle:.3,body:`{float st=smoothstep(.46,.54,abs(fract(vWP.z/11.)-.5)*2.);diffuseColor.rgb*=mix(vec3(.92,1.,.86),vec3(1.03,1.10,.92),st);vec3 b=mac(vWP.xz*.031);float worn=smoothstep(.56,.70,b.r*.7+mac(vWP.xz*.23).g*.3);diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.17,.145,.10),worn*.6);${turf}}`});
  M.skin=std('person',{roughness:.78},{snow:0,wet:.1,macro:.2,grime:.15});
  // road paint: rubbed through to the asphalt in patches
  M.line=std('line',{roughness:.82,polygonOffset:true,polygonOffsetFactor:-4,polygonOffsetUnits:-4},{kind:'ground',puddle:0,snow:.9,salt:1,body:`{float w=mac(vWP.xz*.9).g*.45+mac(vWP.xz*3.7).r*.35+mac(vWP.xz*.12).r*.35;diffuseColor.rgb=mix(diffuseColor.rgb*.82,vec3(.125,.122,.118),smoothstep(.50,.62,w)*.9);}`});
  M.sign=std('sign',{roughness:.62},{snow:.3,macro:.5,grime:.7}); M.wire=new THREE.MeshBasicMaterial({color:0x131416});M.wire.name='wire';ALL.push(M.wire);
  M.chainlink=std('chainlink',{map:linkTex(),alphaTest:.24,transparent:true,depthWrite:false,roughness:.55,metalness:.3,side:THREE.DoubleSide},{snow:0,macro:.3,pre:'if(diffuseColor.a<.02)discard;'});
  M.decal=std('decal',{map:tex.decal,transparent:true,depthWrite:false,roughness:.9,polygonOffset:true,polygonOffsetFactor:-3,polygonOffsetUnits:-3},{snow:.6,kind:''});
  for(const [n,k,p] of [['asphalt',-1,{ground:true,wet:.6,snow:.9,salt:1,loose:4,macro:.55,spots:0}],['concrete',-2,{ground:true,salt:.7,loose:2.4,macro:.5,spots:0}],['paver',-2,{ground:true,salt:.5}],['gravel',-2,{kind:'ground',loose:1.3,macro:.5,spots:0}]])M[n+'G']=std(n+'G',{...tx(n,M[n].normalScale.x),roughness:M[n].roughness,polygonOffset:true,polygonOffsetFactor:k,polygonOffsetUnits:-2},p);
  return M}
// chain-link: 5 cm diamonds of woven wire in a 1 m tile, drawn with a light and a dark edge
function linkTex(){const S=512,c=document.createElement('canvas');c.width=c.height=S;const g=c.getContext('2d'),s=S/18;g.lineCap='round';for(const [w,col,o] of [[3.4,'#4f5351',.7],[2.2,'#a3a7a5',0]]){g.strokeStyle=col;g.lineWidth=w;for(let i=-19;i<38;i++){g.beginPath();g.moveTo(i*s+o,o);g.lineTo(i*s+S+o,S+o);g.moveTo(i*s+o,o);g.lineTo(i*s-S+o,S+o);g.stroke()}}const t=new THREE.CanvasTexture(c);t.wrapS=t.wrapT=THREE.RepeatWrapping;t.colorSpace=THREE.SRGBColorSpace;t.anisotropy=maxA;return t}
// river: slow brown-green water that mirrors the sky overhead and the dark banks low down. Needs attribute float edge (0..1 across the river).
export function water(){const m=new THREE.MeshStandardMaterial({color:0x2b3328,roughness:.07,metalness:0,normalMap:tex.water_n,transparent:true});m.name='water';
  m.onBeforeCompile=s=>{Object.assign(s.uniforms,U);s.vertexShader=s.vertexShader.replace('#include <common>','#include <common>\nvarying vec3 vWP;varying float vUvE;attribute float edge;').replace('#include <begin_vertex>','#include <begin_vertex>\nvUvE=edge;').replace('#include <project_vertex>','#include <project_vertex>\nvWP=(modelMatrix*vec4(transformed,1.)).xyz;');
   s.fragmentShader=s.fragmentShader.replace('#include <common>',`#include <common>\nvarying float vUvE;${COMMON.replace('varying vec3 vLP;varying float vGH;','')}`).replace('#include <envmap_physical_pars_fragment>','#include <envmap_physical_pars_fragment>\n'+REFL)
   .replace('#include <normal_fragment_maps>',`vec2 a=vNormalMapUv;vec3 n1=texture2D(normalMap,a*vec2(1.6,.55)+vec2(.015,-uTime*.045)).xyz*2.-1.,n2=texture2D(normalMap,a*vec2(3.1,1.35)+vec2(-uTime*.012,-uTime*.085)).xyz*2.-1.,n3=texture2D(normalMap,a*vec2(.5,.16)+vec2(.3,-uTime*.018)).xyz*2.-1.;float ds=1./(1.+length(vViewPosition)*.02);vec2 rr=vec2(0.);if(uRain>0.)rr=(vec2(h21(floor(vWP.xz*9.)+floor(uTime*11.)),h21(floor(vWP.xz*9.)+floor(uTime*11.)+3.))-.5)*.10*uRain;vec3 nn=normalize(vec3((n1.xy+n2.xy*.7*ds+n3.xy*.9)*.075+rr*ds,1.));normal=normalize((viewMatrix*vec4(nn.x,nn.z,nn.y,0.)).xyz);`)
   .replace('#include <lights_physical_fragment>',`float e=abs(vUvE-.5)*2.;vec3 m1=mac(vWP.xz*.021);diffuseColor.rgb=mix(vec3(.036,.042,.028),vec3(.115,.10,.066),smoothstep(.62,1.,e))*(.75+.5*m1.r);diffuseColor.a=mix(.95,.5,smoothstep(.82,1.,e));float ice=uSnow*smoothstep(.62,.80,e+.30*(m1.g-.5)+.10*mac(vWP.xz*.23).r);diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.62,.65,.68)*(.8+.4*m1.g),ice);diffuseColor.a=mix(diffuseColor.a,1.,ice);roughnessFactor=mix(roughnessFactor,.7,ice);\n#include <lights_physical_fragment>`)
   .replace('#include <lights_fragment_end>',`#include <lights_fragment_end>\n#ifdef USE_ENVMAP\n{vec3 Vw=normalize(vWP-cameraPosition),wN=inverseTransformDirection(normal,viewMatrix),R=reflect(Vw,wN);float F=.02+.98*pow(1.-clamp(-dot(wN,Vw),0.,1.),5.);reflectedLight.indirectSpecular=mix(streetRefl(R,vWP*.4,.10),reflectedLight.indirectSpecular,ice)*mix(F,1.,ice);}\n#endif`)
   .replace('#include <opaque_fragment>','#include <opaque_fragment>\ngl_FragColor.rgb=min(max(gl_FragColor.rgb,vec3(0.)),vec3(24.));')};return m}
