// Final image: contact shading from the depth buffer (no second scene draw, so leaves, wires and water leave no halos), soft lens glow, exposure,
// a film-like tone curve (AgX), a dull Midwest grade, vignette and fine grain. Quality 0 drops shading and multisampling for a cheap edge filter.
import * as THREE from 'three';
const VS='varying vec2 vUv;void main(){vUv=position.xy*.5+.5;gl_Position=vec4(position.xy,0.,1.);}';
const tri=new THREE.BufferGeometry();tri.setAttribute('position',new THREE.Float32BufferAttribute([-1,-1,0,3,-1,0,-1,3,0],3));
const cam=new THREE.Camera(),mesh=new THREE.Mesh(tri),sc=new THREE.Scene();mesh.frustumCulled=false;sc.add(mesh);
const mat=(uniforms,fragmentShader,o={})=>new THREE.ShaderMaterial({uniforms,vertexShader:VS,fragmentShader:'varying vec2 vUv;\n'+fragmentShader,depthTest:false,depthWrite:false,toneMapped:false,...o});
const v=x=>({value:x}); let ctx,R,rt,ao,ao2,B=[],W=8,H=8,Q=2,frame=0; const BN=5;
const DEPTH=`uniform highp sampler2D tD;uniform vec4 uP;uniform vec2 uNF;float lin(float d){return uNF.x*uNF.y/(uNF.y-d*(uNF.y-uNF.x));}
vec3 vp(vec2 u){float z=lin(textureLod(tD,u,0.).r);return vec3((u*2.-1.)*uP.xy*z,z);}`;
// horizon search around each pixel: how much of the open sky above this surface is hidden within about two metres
const AO=mat({tD:v(null),uP:v(new THREE.Vector4),uNF:v(new THREE.Vector2),uPx:v(new THREE.Vector2),uK:v(1),uF:v(0)},`${DEPTH}uniform vec2 uPx;uniform float uK,uF;
vec2 tc(vec2 u){return (floor(u/uPx)+.5)*uPx;} // read depth exactly at pixel centres, otherwise flat ground shades itself in stripes
void main(){vec2 vUv=tc(gl_FragCoord.xy*2.*uPx-uPx*.5);float d=textureLod(tD,vUv,0.).r;if(d>=.99999){gl_FragColor=vec4(1.,0.,0.,1.);return;}vec3 p=vp(vUv);if(p.z>110.){gl_FragColor=vec4(1.,p.z/200.,0.,1.);return;}
 vec3 r=vp(vUv+vec2(uPx.x,0.))-p,l=p-vp(vUv-vec2(uPx.x,0.)),t=vp(vUv+vec2(0.,uPx.y))-p,b=p-vp(vUv-vec2(0.,uPx.y));vec3 dx=abs(r.z)<abs(l.z)?r:l,dy=abs(t.z)<abs(b.z)?t:b;vec3 n=normalize(cross(dy,dx));
 float rad=1.9;float px=clamp(rad/(p.z*uP.y)*.5,.004,.22);vec2 g=floor(gl_FragCoord.xy);float ig=fract(52.9829189*fract(dot(g,vec2(.06711056,.00583715))+uF*.618));float ij=fract(ig*7.13+.37);float occ=0.;
 for(int i=0;i<DIRS;i++){float a=(float(i)+ig)*3.14159265/float(DIRS)*2.;vec2 dir=vec2(cos(a)*uP.y/uP.x,sin(a))*px;float h=0.;
  for(int j=0;j<STEPS;j++){float s=(float(j)+.3+ij*.7)/float(STEPS);s*=s;vec2 uq=tc(vUv+dir*max(s,uPx.y*1.5/px));if(uq.x<0.||uq.y<0.||uq.x>1.||uq.y>1.)break;vec3 q=vp(uq)-p;float L=length(q);float c=dot(q,n)/max(L,1e-4);float f=clamp(1.-L/rad,0.,1.);h=max(h,(c-.08)*f*smoothstep(0.,.02,L));}
  occ+=h;}
 float A=clamp(1.-occ/float(DIRS)*1.55,0.,1.);A=mix(A,1.,smoothstep(55.,110.,p.z));gl_FragColor=vec4(A,p.z/200.,0.,1.);}`,{defines:{DIRS:6,STEPS:5}});
const BLUR=mat({t:v(null),uPx:v(new THREE.Vector2)},`uniform sampler2D t;uniform vec2 uPx;void main(){vec2 c=texture2D(t,vUv).rg;float s=0.,w=0.;for(int x=-2;x<=1;x++)for(int y=-2;y<=1;y++){vec2 q=texture2D(t,vUv+(vec2(x,y)+.5)*uPx).rg;float k=max(0.,1.-abs(q.g-c.g)/(c.g*.06+.0006));s+=q.r*k;w+=k;}gl_FragColor=vec4(w>0.?s/w:c.r,c.g,0.,1.);}`);
const DOWN=mat({t:v(null),uPx:v(new THREE.Vector2),uFirst:v(0)},`uniform sampler2D t;uniform vec2 uPx;uniform float uFirst;vec3 s(vec2 o){vec3 c=texture2D(t,vUv+o*uPx).rgb;c=min(max(c,vec3(0.)),vec3(12.));if(!(c.r+c.g+c.b<100.))c=vec3(0.);return c;}
void main(){vec3 a=s(vec2(-1.,-1.)),b=s(vec2(1.,-1.)),c=s(vec2(-1.,1.)),d=s(vec2(1.,1.)),e=s(vec2(0.));if(uFirst>.5){vec4 w=1./(1.+vec4(max(a.r,max(a.g,a.b)),max(b.r,max(b.g,b.b)),max(c.r,max(c.g,c.b)),max(d.r,max(d.g,d.b))));gl_FragColor=vec4((a*w.x+b*w.y+c*w.z+d*w.w)/(w.x+w.y+w.z+w.w),1.);}else gl_FragColor=vec4((a+b+c+d)*.2+e*.2,1.);}`);
const UP=mat({t:v(null),uPx:v(new THREE.Vector2),uA:v(1)},`uniform sampler2D t;uniform vec2 uPx;uniform float uA;void main(){vec3 c=texture2D(t,vUv).rgb*4.;for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)c+=texture2D(t,vUv+vec2(x,y)*uPx).rgb;c+=2.*(texture2D(t,vUv+vec2(uPx.x,0.)).rgb+texture2D(t,vUv-vec2(uPx.x,0.)).rgb+texture2D(t,vUv+vec2(0.,uPx.y)).rgb+texture2D(t,vUv-vec2(0.,uPx.y)).rgb);gl_FragColor=vec4(c/16.*uA,1.);}`,{blending:THREE.AdditiveBlending,transparent:true});
const OUT=mat({t:v(null),tA:v(null),tB:v(null),tD:v(null),uP:v(new THREE.Vector4),uNF:v(new THREE.Vector2),uPx:v(new THREE.Vector2),uAP:v(new THREE.Vector2),toneMappingExposure:v(1),uBloom:v(.05),uAO:v(1),uSat:v(1),uCon:v(1.1),uT:v(0),uNight:v(0),uVig:v(.2),uGrain:v(.02)},`#include <tonemapping_pars_fragment>
${DEPTH}uniform sampler2D t,tA,tB;uniform vec2 uPx,uAP;uniform float uBloom,uAO,uSat,uCon,uT,uNight,uVig,uGrain;
vec3 src(vec2 u){vec3 c=texture2D(t,u).rgb;if(!(c.r+c.g+c.b<1000.))c=vec3(0.);return max(c,vec3(0.));}
float lm(vec3 c){return dot(c,vec3(.2126,.7152,.0722));}
#ifdef FXAA
vec3 px(vec2 u){vec3 c=src(u);return c/(1.+lm(c)*toneMappingExposure);}
vec3 edge(vec2 u){float nw=sqrt(lm(px(u+vec2(-1.,-1.)*uPx))),ne=sqrt(lm(px(u+vec2(1.,-1.)*uPx))),sw=sqrt(lm(px(u+vec2(-1.,1.)*uPx))),se=sqrt(lm(px(u+uPx)));vec3 M=px(u);float m=sqrt(lm(M));float lo=min(m,min(min(nw,ne),min(sw,se))),hi=max(m,max(max(nw,ne),max(sw,se)));vec2 d=vec2(-((nw+ne)-(sw+se)),(nw+sw)-(ne+se));
 float k=max((nw+ne+sw+se)*.03125,.0078);d=clamp(d/(min(abs(d.x),abs(d.y))+k),-8.,8.)*uPx;vec3 a=.5*(px(u+d*(-1./6.))+px(u+d*(1./6.))),b=a*.5+.25*(px(u-d*.5)+px(u+d*.5));float lb=sqrt(lm(b));vec3 c=(lb<lo||lb>hi)?a:b;return c/max(1.-lm(c)*toneMappingExposure,.02);}
#endif
float gr(vec2 p){return fract(sin(dot(p,vec2(12.9898,78.233)))*43758.5453);}
void main(){vec2 u=vUv,q=u-.5;
#ifdef FXAA
 vec3 c=edge(u);
#else
 vec3 c=src(u);
#ifdef FRINGE
 vec2 o=q*dot(q,q)*.0022;c.r=src(u+o).r;c.b=src(u-o).b;
#endif
#endif
#ifdef SHADE
 float z=lin(texture2D(tD,u).r);float s=0.,w=1e-4;for(int i=0;i<4;i++){vec2 g=(vec2(i&1,i>>1)*2.-1.)*.75*uAP;vec2 a=texture2D(tA,u+g).rg;float k=1./(.02+abs(a.g*200.-z)/z);s+=a.r*k;w+=k;}float A=mix(1.,s/w,uAO);
 float lit=lm(c)*toneMappingExposure;A=mix(A,1.,smoothstep(.45,2.2,lit)*.6);c*=mix(vec3(A),vec3(1.),vec3(.06,.03,.0)*(1.-A)*2.);
#ifdef SHOWAO
 gl_FragColor=vec4(vec3(A),1.);return;
#endif
#endif
 vec3 bl=texture2D(tB,u).rgb;c=mix(c,bl,uBloom);
 c=AgXToneMapping(c);c=pow(max(c,vec3(0.)),vec3(1./2.2));
 // grade in display space: a gentle S curve, muted colour, cool shadows, very slightly warm paper white
 c=clamp(c,0.,1.);vec3 S=c*c*(3.-2.*c);c=mix(c,S,uCon);float L=lm(c);c=mix(vec3(L),c,uSat);c+=vec3(-.004,.000,.006)*(1.-L)*(1.-uNight*.5);c*=mix(vec3(1.),vec3(1.006,1.,.984),L);
 float vg=dot(q*vec2(1.05,1.15),q*vec2(1.05,1.15));c*=1.-uVig*smoothstep(.10,.62,vg)*1.4;
 float n=gr(gl_FragCoord.xy+fract(uT)*vec2(113.,71.))+gr(gl_FragCoord.xy*1.37+fract(uT*1.7)*vec2(37.,91.))-1.;c+=n*uGrain*(1.-.65*L);gl_FragColor=vec4(clamp(c,0.,1.),1.);}`);
export const debug={AO,OUT}; // for tests: OUT.defines.SHOWAO=1 shows the shading alone
const pass=(m,to)=>{mesh.material=m;R.setRenderTarget(to);R.render(sc,cam)};
const target=(w,h,o={})=>new THREE.WebGLRenderTarget(Math.max(1,w|0),Math.max(1,h|0),{type:THREE.HalfFloatType,depthBuffer:false,...o});
function free(){for(const t of [rt,ao,ao2,...B])t?.dispose();rt?.depthTexture?.dispose();B=[];rt=ao=ao2=null}
function make(){free();const dt=new THREE.DepthTexture(W,H,THREE.UnsignedIntType);dt.minFilter=dt.magFilter=THREE.NearestFilter;rt=target(W,H,{depthBuffer:true,depthTexture:dt,samples:Q?4:0});rt.texture.minFilter=rt.texture.magFilter=THREE.LinearFilter;rt.texture.generateMipmaps=false;
  if(Q){ao=target(W/2,H/2);ao2=target(W/2,H/2)}const n=Q?BN:4;for(let i=0;i<n;i++)B.push(target(W>>(i+1),H>>(i+1)));
  const d={};if(!Q)d.FXAA=1;else{d.SHADE=1;if(Q>1)d.FRINGE=1}OUT.defines=d;OUT.needsUpdate=true;AO.defines={DIRS:Q>1?6:4,STEPS:Q>1?5:4};AO.needsUpdate=true}
export function init(c){ctx=c;R=c.renderer;make()}
export function setQuality(q){if(q==Q&&rt)return;Q=q;if(R)make()}
export function resize(w,h,r){w=Math.floor(w*r);h=Math.floor(h*r);if(w==W&&h==H)return;W=Math.max(8,w);H=Math.max(8,h);if(R)make()}
export function render(){const c=ctx.cam,a=ctx.atmo,cl=a?.cloud??0,ni=a?.night??0,auto=R.autoClear;frame++;
  R.setRenderTarget(rt);R.render(ctx.scene,c);R.autoClear=true;const ty=Math.tan(c.fov*Math.PI/360)/c.zoom;for(const m of [AO,OUT]){m.uniforms.tD.value=rt.depthTexture;m.uniforms.uP.value.set(ty*c.aspect,ty,0,0);m.uniforms.uNF.value.set(c.near,c.far)}
  if(ao){AO.uniforms.uPx.value.set(1/W,1/H);AO.uniforms.uF.value=0;pass(AO,ao);BLUR.uniforms.t.value=ao.texture;BLUR.uniforms.uPx.value.set(1/ao.width,1/ao.height);pass(BLUR,ao2)}
  let s=rt.texture,w=W,h=H;B.forEach((t,i)=>{DOWN.uniforms.t.value=s;DOWN.uniforms.uPx.value.set(1/w,1/h);DOWN.uniforms.uFirst.value=i?0:1;pass(DOWN,t);s=t.texture;w=t.width;h=t.height});R.autoClear=false;for(let i=B.length-1;i>0;i--){UP.uniforms.t.value=B[i].texture;UP.uniforms.uPx.value.set(1/B[i].width,1/B[i].height);UP.uniforms.uA.value=.85;pass(UP,B[i-1])}R.autoClear=true;
  const o=OUT.uniforms;o.t.value=rt.texture;o.tA.value=ao2?.texture??null;o.tB.value=B[0].texture;o.uPx.value.set(1/W,1/H);o.uAP.value.set(1/(ao2?.width??W),1/(ao2?.height??H));o.toneMappingExposure.value=a?.exposure??1;
  o.uBloom.value=(.022+.030*ni)/2.2;o.uAO.value=.92;o.uSat.value=1.06-.10*cl;o.uCon.value=.55;o.uNight.value=ni;o.uT.value=(frame*.6180339)%1;pass(OUT,null);R.autoClear=auto}
