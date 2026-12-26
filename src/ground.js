// The city floor: roads, curbs, sidewalks, lots, lawns, rails, track, bridges and near grass.
// Exact shapes come from data/ground.bin (made by tools/ground_bake.py); wear, cracks, paint, dirt and leaves are added per pixel here.
import * as THREE from 'three'; import * as W from './world.js'; import {M,U,tex} from './materials.js'; import {track,place,kit} from './kit.js'; import {addPoly,addCircle} from './collide.js'; import {buildRiver,HT} from './water.js';
const tick=()=>new Promise(r=>setTimeout(r,0)),{height,ss,hash}=W;
export const api={}; // stalls [{x,z,yaw,kind}], drives [{x,z,yaw,len}], stops [{x,z,yaw,signal,road}], doors {buildingIndex:[x,z]}, railTop(x,z) = rail head above height()
const G={uInfo:{value:null},uBox:{value:new THREE.Vector4()},uFall:{value:1},uDead:{value:1},uDet:{value:1}};
// ---------- shared shader code ----------
const LIB=`varying vec3 gWP;varying vec2 gST;varying vec4 gK;uniform sampler2D uInfo;uniform vec4 uBox;uniform float uFall,uDead,uDet;
float g21(vec2 p){vec3 q=fract(vec3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}
vec2 g22(vec2 p){vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return fract((q.xx+q.yz)*q.zy);}
float gn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(g21(i),g21(i+vec2(1,0)),f.x),mix(g21(i+vec2(0,1)),g21(i+vec2(1,1)),f.x),f.y);}
float gf(vec2 p){return gn(p)*.5+gn(p*2.03+7.1)*.3+gn(p*4.1+3.7)*.2;}
float ge(vec2 p){vec2 i=floor(p),f=fract(p);float a=8.,b=8.;for(int y=-1;y<2;y++)for(int x=-1;x<2;x++){vec2 g=vec2(x,y);float d=length(g+g22(i+g)-f);if(d<a){b=a;a=d;}else if(d<b)b=d;}return b-a;}
float ln(float d,float w,float px){return (1.-smoothstep(w,w+px*1.2+.0015,d))*clamp(w*2./px+.12,0.,1.);} // antialiased line that fades instead of shimmering
float lum(vec3 c){return dot(c,vec3(.3,.5,.2));}
const vec3 DIRT=vec3(.105,.080,.055);
void leaves(vec2 p,float dens,float d,float px,inout vec3 c,inout float ro){dens=clamp(dens,0.,.95);float f=(1.-smoothstep(16.,42.,d))*step(.5,uDet);
 c=mix(c,vec3(.150,.098,.055)*(.7+.6*gn(p*2.3)),dens*.42*(1.-f));if(f<=0.||dens<.004)return;
 for(int k=0;k<3;k++){float fk=float(k),s=.16+.045*fk;vec2 q=mat2(.8,.6,-.6,.8)*p;q=(k==1?q:k==2?q.yx:p)/s+fk*17.3;vec2 i=floor(q),r=g22(i);if(g21(i+3.7)>dens)continue;vec2 v=(fract(q)-.5-(r-.5)*.34)*s;float a=r.x*6.28;v=mat2(cos(a),-sin(a),sin(a),cos(a))*v;v.x*=1.2+.9*r.y;
  float R=(.032+.022*r.y)*(1.-.30*abs(sin(atan(v.y,v.x)*2.5+.6)));float l=length(v),m=(1.-smoothstep(R-px*.6,R+px*.6,l))*f;c*=1.-.45*f*(1.-smoothstep(R,R+.014,length(v+vec2(.006))));
  float h=g21(i+8.8);vec3 lc=h<.45?vec3(.135,.078,.042):h<.75?vec3(.215,.128,.062):h<.9?vec3(.27,.19,.085):vec3(.075,.052,.036);lc*=.75+.5*gn(v*90.)-.25*(1.-smoothstep(.0,.004,abs(v.y)));c=mix(c,lc,m);ro=mix(ro,.85,m);}}
`;
const HEAD=`{vec2 p=gWP.xz;float d=length(vViewPosition),px=max(length(vec2(length(dFdx(p)),length(dFdy(p))))*.7,.0006);vec4 inf=texture2D(uInfo,(p-uBox.xy)/uBox.zw);float eR=(128.-inf.r*255.)/20.,eH=(inf.g*255.-128.)/20.,K=floor(gK.y+.5),pa=gK.z,sd=gK.w/255.,s=gST.x,t=gST.y,at=abs(t),ro=roughnessFactor,nr=1.-smoothstep(22.,55.,d);vec3 c=diffuseColor.rgb;vec2 gN=vec2(0.);vec3 avg=textureLod(map,vMapUv,9.).rgb;float det=clamp(lum(c)/max(lum(avg),.01),.35,1.9);`;
const TAIL=`diffuseColor.rgb=max(c,vec3(.004));roughnessFactor=clamp(ro,.05,1.);normal=normalize(normal-(viewMatrix*vec4(gN.x,0.,gN.y,0.)).xyz);}`;
const ASPHALT=`float jn=step(9.5,K);K-=jn*10.;float road=step(K,5.5),bad=clamp((6.-pa)/5.,0.,1.),cl=K<1.5?1.9:K<2.5?4.1:K<3.5?4.3:2.1,Ls=lum(avg);
 float big=gf(p*.055+sd*9.),mid=gf(p*.6);vec2 wp=p+.32*vec2(gn(p*1.25),gn(p*1.25+9.))+.05*vec2(gn(p*9.),gn(p*9.+4.));
 vec3 base=mix(vec3(.118,.116,.113),vec3(.168,.163,.154),clamp(bad*1.1+.25*sd,0.,1.));if(K>7.5)base=vec3(.15,.145,.135);if(K>5.5&&K<6.5)base*=.92+.3*sd;
 c=base*mix(1.,det,.75)*(.80+.40*big)*(.90+.20*mid);
 float wh=road*(1.-.6*jn)*(exp(-pow((abs(at-cl)-.82)/.27,2.)));c*=1.+wh*.10*(1.-bad*.5);
 float drip=(road>.5?exp(-pow((at-cl)/.30,2.))*(.35+.65*gn(vec2(s*.12,2.+sd*30.)))*(1.-.5*jn):0.);c*=1.-.20*drip;
 // old repairs: rectangles of newer or older asphalt with sealed edges
 vec2 q=(road>.5?gST:mat2(.96,.28,-.28,.96)*p)+sd*vec2(97.,.0),cs=vec2(8.3,3.7),i=floor(q/cs),f=q-i*cs,r1=g22(i+.5),r2=g22(i+9.1),hs=vec2(.35+r1.x*r1.x*3.4,.35+r1.y*1.2);float has=step(g21(i+4.4),mix(.02,.58,bad)+(K>5.5?.12:0.));vec2 e2=abs(f-mix(hs,cs-hs,r2))-hs;float de=max(e2.x,e2.y)+(gn(p*2.6)-.5)*.07,inp=has*(1.-smoothstep(-px,px,de));float ptone=g21(i+2.2);
 c=mix(c,c*mix(.72,1.16,ptone)*(.92+.16*gn(p*14.)),inp);float seal=has*(1.-smoothstep(.022,.034+px,abs(de)))*step(.35,g21(i+6.6));c=mix(c,vec3(.050,.049,.047),seal*(.25+.55*gn(p*1.1)));ro=mix(ro,.62,seal);
 // long cracks: open and dark on bad pavement, filled with tar on fair pavement
 float cm=smoothstep(.70-.44*bad,.82-.36*bad,gn(p*.23+sd*7.)*.75+.35*gn(p*.9+5.)+.05*mid)*(pa>7.5?.35:1.),e1=ge(wp/3.3)*1.55;
 if(road>.5){float sj=s+.35*gn(vec2(t*.8,sd*40.))+.10*gn(vec2(t*5.,1.)),ci=floor(sj/9.7),tc=abs(sj-(ci+.2+.6*g21(vec2(ci,sd*77.)))*9.7);tc+=step(.35+.6*bad,g21(vec2(ci,sd*13.)))*9.;e1=min(e1,mix(9.,tc,step(.01,cm+.6)));cm=max(cm,step(tc,.2));
  float sm=abs(at-(K>1.5&&K<3.5?1.6:.05)+.05*gn(vec2(s*.7,3.)));if(pa<7.5&&K!=1.)sm+=9.*step(.7,gn(vec2(s*.05,sd*9.))) ;else sm=9.;if(sm<e1){e1=sm;cm=max(cm,.9);}}
 cm*=1.-.75*inp;float tar=step(3.5,pa)*step(pa,7.6)*step(K>5.5?.62:.22,gn(p*.06+3.+sd*5.));float crk=ln(e1,mix(.004,.013,bad)*(.5+gn(p*4.)),px)*cm;
 if(tar>.5){float tb=(1.-smoothstep(.014,.026+px,e1+(gn(p*6.)-.5)*.030))*cm;c=mix(c,vec3(.046,.045,.045)*(.8+.5*gn(p*3.)),tb*(.55+.4*gn(p*.7)));ro=mix(ro,.50,tb);}else{c=mix(c,vec3(.022,.020,.018),crk*.85);c=mix(c,c*1.13,(1.-smoothstep(.01,.10,e1))*cm*(1.-crk)*bad*nr);}
 // alligator cracking where the base has failed, mostly in the wheel paths and near the edge
 float al=smoothstep(.70-.40*bad,.80-.34*bad,gf(p*.27+sd*5.)+.14*wh+.12*exp(-max(eR,0.)/.7))*step(pa,5.5)*(1.-inp*.8)*step(.5,road)*(1.-jn);if(al>.01){float e3=ge(wp*9.)/9.*.55,ac=ln(e3,.0022,px)*(1.-smoothstep(.006,.02,px))*smoothstep(.35,.62,gn(p*1.3+3.));vec2 pc=floor(wp*5.2);c*=1.-al*(.10+.12*(1.-nr));c=mix(c,vec3(.035,.032,.029),ac*al*.6);c*=1.+al*nr*.16*(gn(wp*4.3)-.5);gN+=al*nr*.10*(vec2(gn(wp*5.2),gn(wp*5.2+5.))-.5);}
 // potholes: ragged edge, stones and dirt at the bottom
 if(pa<4.5||K>5.5&&K<6.5){vec2 hi=floor(p/5.3),hr=g22(hi+1.7);float hp=step(g21(hi+8.2),pow(bad,1.6)*.42+(K>5.5?.03:0.));if(hp>.5){vec2 v=(fract(p/5.3)-.25-.5*hr)*5.3;float R=.13+.30*g21(hi+3.3),l=length(v*vec2(1.,.75+.5*hr.x))-R*(.72+.5*gn(p*5.5)+.12*gn(p*22.));float in_=1.-smoothstep(-px,px+.006,l);
   vec3 st=mix(vec3(.085,.072,.056),vec3(.21,.20,.18),step(.62,g21(floor(p*38.)))*nr*.8+.1);c=mix(c,vec3(.10,.095,.09),(1.-smoothstep(.0,.07,l))*.5);c=mix(c,st*(.55+.45*smoothstep(0.,-.10,l)),in_);gN-=normalize(v+1e-4)*(1.-smoothstep(.0,.07,abs(l+.03)))*.55*nr;ro=mix(ro,.97,in_);}}
 // drips and stains where cars stand
 if(K>5.5){vec2 oi=floor(p/2.7);vec2 v=(fract(p/2.7)-.3-.4*g22(oi+2.))*2.7;float o=step(g21(oi+5.),K<7.5?.34:.0)*(1.-smoothstep(.05,.34*(.5+gn(p*3.)),length(v)));c*=1.-.45*o;}
 // painted lines worn thin by tires
 float wn=gn(p*21.)*.45+gn(p*5.)*.35+gn(p*.8)*.35+.35*wh,wear=smoothstep(.98,.55,wn+.22*(1.-pa/10.));vec3 yel=vec3(.42,.27,.055),wht=vec3(.44,.44,.42);
 if(jn<.5&&road>.5){float a=0.,b=0.,y;if(K<1.5&&K>.5)a=ln(abs(at-.13),.05,px);else if(K<3.5&&K>1.5){y=K<2.5?1.75:1.85;float side=t>0.?1.:-1.;a=ln(abs(at-y-.09),.05,px)+ln(abs(at-y+.14),.05,px)*step(fract(s/12.2),.25);if(K>2.5)b=ln(abs(at-6.8),.055,px);}
  c=mix(c,yel*(.7+.4*det*.5),a*wear*.85);c=mix(c,wht*(.7+.4*det*.5),b*wear*.85);}
 // grit, dirt and leaves collected along the edge
 float edge=road>.5?max(eR,0.):max(-eH,0.);float g1=exp(-edge/(.14+.30*gn(p*.9)));float soft=(K>4.5&&K!=6.)?1.:0.;c=mix(c,DIRT*(.9+.7*gn(p*12.))*mix(1.35,1.,soft),clamp(g1*(.35+.75*gf(p*2.1)),0.,1.)*mix(.75,1.,soft));
 if(soft>.5||pa<3.5&&road<.5){float er=(1.-smoothstep(.0,.30*gf(p*1.7)+.03,edge));c=mix(c,mix(DIRT*1.3,vec3(.19,.18,.165),step(.55,g21(floor(p*34.)))*nr),er);ro=mix(ro,.98,er);}
 c=mix(c,vec3(.075,.085,.035)*(.7+.6*gn(p*40.)),(1.-smoothstep(.0,.05+.10*gn(p*3.1),edge))*step(.60,gn(p*1.9))*.8*nr);
 leaves(p,uFall*(inf.b*.10+(road>.5?.85:.45)*exp(-edge/.28)*smoothstep(.25,.75,gn(p*.45)+inf.b*.35)),d,px,c,ro);`;
const CONCRETE=`float L=K>4.5?3.:K>3.5?3.:K>.5&&K<1.5?3.05:1.52,j=s/L,si=floor(j),fj=abs(j-floor(j+.5))*L;float tj=9.;float ti=0.;if(K>1.5&&K<2.5){ti=floor(t/1.52);tj=abs(t/1.52-floor(t/1.52+.5))*1.52;}if(K>3.5&&K<4.5)tj=abs(at-1.5)<.0?9.:9.;
 vec2 id=vec2(si,ti+floor(sd*255.+.5)*3.);float h=g21(id+.5),h2=g21(id+7.7),h3=g21(id+3.1);float bad=clamp((8.-pa)/5.,0.,1.);
 vec3 base=mix(vec3(.218,.208,.190),vec3(.258,.247,.227),h);if(h2>.94)base=vec3(.315,.305,.285);else if(h2<.06)base=vec3(.180,.172,.158);if(K>.5&&K<1.5)base=vec3(.255,.246,.228);if(K>4.5)base=vec3(.215,.207,.192);
 c=base*mix(1.,det,.8)*(.80+.34*gf(p*.8))*(.93+.14*gn(p*19.));
 // slabs settle at their own angles
 if(K<3.5&&(K<.5||K>1.5))gN+=(g22(id+1.1)-.5)*.045*nr;
 // water stains, spalling, grime
 float st=smoothstep(.50,.80,gf(p*.42+11.));c*=1.-.26*st;float sp=smoothstep(.66,.74,gf(p*1.9+sd*20.))*bad;c=mix(c,c*mix(.72,1.12,step(.5,gn(p*60.))),sp*nr);
 float jd=min(fj,tj);float jw=.006+.007*h3,jl=ln(jd+(gn(p*24.)-.5)*.007,jw,px);float grime=exp(-jd/.05)*.35;c*=1.-grime*(.4+.6*gn(p*3.));vec3 fillc=mix(vec3(.040,.034,.027),vec3(.070,.082,.032),step(.58,gn(p*1.7+3.))*(.4+.6*uFall));c=mix(c,fillc,jl*.92);
 gN+=0.*vec2(jl);
 // cracks: some slabs are split, corners broken
 float cr=step(h3,.10+.38*bad)*(K>.5&&K<1.5?.4:1.);if(cr>.0){vec2 v=vec2((j-si-.5)*L,t);float a=h*6.28;float cd=abs(dot(v,vec2(cos(a),sin(a)))+(h2-.5)*.7+.16*(gn(p*2.7)-.5)+.05*(gn(p*13.)-.5));float ck=ln(cd,.003+.005*bad*gn(p*5.),px)*cr;c=mix(c,vec3(.040,.035,.028),ck*.9);if(h>.88){float c2=ln(ge(p*1.35+.12*vec2(gn(p*6.),gn(p*6.+3.)))*.37,.003,px);c=mix(c,vec3(.045,.038,.03),c2*.55*smoothstep(.50,.72,gn(p*1.1+9.))*(1.-smoothstep(.004,.03,px)));}c=mix(c,vec3(.075,.085,.035),(1.-smoothstep(.0,.03,cd))*step(.72,gn(p*2.3))*cr*nr*.7);}
 // gum and spots where people walk
 if(K>1.5&&K<2.5){vec2 gi=floor(p/.31),v=(fract(p/.31)-.2-.6*g22(gi))*.31;float gm=step(g21(gi+4.),.16)*(1.-smoothstep(.009+.008*g21(gi),.013+.009*g21(gi)+px,length(v)));c=mix(c,vec3(.075,.073,.070),gm*.75*nr);}
 // tire scuffs and dirt on the curb face, soil and moss creeping over the edges
 if(K>.5&&K<1.5){float v=1.-clamp(gK.x/150.,0.,1.);float vert=step(vNormalW.y,.6);c*=1.-vert*(.25+.35*gn(vec2((p.x+p.y)*1.3,v*3.)));c=mix(c,DIRT*.8,vert*smoothstep(.45,1.,v+.35*gn(p*3.)-.1));c=mix(c,vec3(.06),vert*step(.62,gn(vec2((p.x+p.y)*.5,1.)))*smoothstep(.35,.5,1.-v)*.45);c=mix(c,base*.45,(1.-vert)*step(.80,gn(p*1.3))*.5);}
 float ed=max(-eH,0.);if(K<.5||K>2.5&&K<4.5){float cre=.02+.13*smoothstep(.35,.8,gn(p*1.15));float ov=1.-smoothstep(cre*.6,cre,ed+.03*(gn(p*17.)-.5));c=mix(c,mix(DIRT,vec3(.085,.082,.04),step(.5,gn(p*31.))*nr),ov*.95);c=mix(c,c*.72,exp(-ed/.16)*.6);ro=mix(ro,.97,ov);}
 if(K>4.5){float gd=exp(-max(eR,0.)/.16);c=mix(c,DIRT*(.8+.8*gn(p*14.)),clamp(gd*(.3+.9*gf(p*1.6)),0.,.95));c*=1.-.25*smoothstep(.2,.45,eR);}
 float lv=inf.b*.16;if(K<.5||K>2.5)lv+=.40*exp(-ed/.16)*gn(p*.8);if(K>4.5)lv+=.95*exp(-max(eR,0.)/.22)*smoothstep(.2,.7,gn(p*.45)+inf.b*.4);if(K>1.5&&K<2.5)lv*=.35;leaves(p,uFall*lv,d,px,c,ro);`;
const GRAVEL=`float big=gf(p*.12);float bal=step(K,1.5);
 if(bal>.5){c=mix(vec3(.17,.155,.138),vec3(.215,.205,.192),big)*det*(.85+.3*gn(p*1.1));c=mix(c,vec3(.115,.082,.058),smoothstep(.5,.85,gf(p*.35))*.55);if(K>.5){float wd=smoothstep(.45,.62,gf(p*.9)+.25*(1.-exp(-1.)));c=mix(c,mix(DIRT,vec3(.12,.115,.055),gn(p*6.))*det,wd*.75);}ro=.98;leaves(p,uFall*inf.b*.25,d,px,c,ro);}
 else if(K<2.5){c=mix(vec3(.155,.115,.092),vec3(.185,.150,.125),big)*mix(1.,det,.45)*(.85+.3*gn(p*.7));for(int k=0;k<4;k++){float l=ln(abs(t+(float(k)-1.5)*1.7),.025,px);c=mix(c,vec3(.34,.33,.31),l*smoothstep(.75,.35,gn(p*3.)*.6+gn(p*.4)*.5)*.6);}float ed=max(-eH,0.);c=mix(c,vec3(.09,.09,.042)*det,(1.-smoothstep(.0,.05+.45*gn(p*.9),ed))*.9);leaves(p,uFall*(inf.b*.12+.2*exp(-ed/.4)),d,px,c,ro);}
 else{c=mix(vec3(.165,.150,.128),vec3(.225,.210,.185),big)*mix(1.,det,.85);float mud=smoothstep(.45,.7,gf(p*.33+4.));c=mix(c,DIRT*1.15*mix(1.,det,.5),mud*.7);float ed=max(-eH,0.);float wd=smoothstep(.60,.72,gf(p*.7)+.30*exp(-ed/.5));c=mix(c,mix(vec3(.085,.09,.04),vec3(.16,.13,.07),gn(p*4.))*det,wd*.85);leaves(p,uFall*(inf.b*.2+.3*exp(-ed/.4)),d,px,c,ro);}`;
const GRASS=`float n1=gf(p*.045),n2=gf(p*.33+5.),n3=gn(p*2.1),wy=gWP.y+6.;
 vec3 live=mix(vec3(.072,.082,.036),vec3(.100,.104,.050),n3),dead=mix(vec3(.158,.138,.088),vec3(.118,.100,.063),n3),tired=mix(live,dead,clamp(.25+1.1*(n1*.55+n2*.6-.30),0.,1.));
 vec3 lush=mix(c,mix(vec3(.075,.105,.032),vec3(.135,.150,.055),n2)*det,.6);c=mix(lush,tired*mix(1.,det,.85),uDead);
 float hd=max(eH,0.);float bare=smoothstep(.60,.70,gf(p*.19+2.)+.05*n3)*.9;bare=max(bare,(1.-smoothstep(.0,.10+.42*gn(p*.8),hd+.05*(n3-.5)))*.85);
 if(K>.5){vec2 v=vec2(gST);c=mix(c,vec3(.10,.115,.045)*det,.45);bare=max(bare,smoothstep(.55,.72,gf(p*.10+8.)+.06*n3)*.85);}
 bare=mix(bare,1.,smoothstep(1.15,.35,wy+.5*n2-.25));vec3 mudc=DIRT*(.75+.5*n3)*mix(1.,det,.45);mudc=mix(mudc,vec3(.045,.038,.028),smoothstep(.30,-.10,wy));c=mix(c,mudc,bare);ro=mix(ro,mix(.97,.55,smoothstep(.35,.0,wy)),bare);
 if(nr>.0){float peb=step(.93,g21(floor(p*26.)))*bare;c=mix(c,vec3(.17,.16,.145),peb*.6*nr);float bl=gn(vec2(p.x*70.+p.y*20.,p.y*70.-p.x*20.));c*=mix(1.,.72+.55*bl,nr*(1.-bare)*.8);}
 leaves(p,uFall*(.03+inf.b*(.50+.55*n2))*(1.-.6*smoothstep(.6,.2,wy))+uFall*.25*exp(-hd/.5)*inf.b,d,px,c,ro);`;
const PAINT=`float w=gn(p*23.)*.45+gn(p*6.)*.35+gn(p*.9+sd*9.)*.40;float a=smoothstep(.96,.50,w+.10*sd);vec3 pc=K<.5?vec3(.40,.40,.385):K<1.5?vec3(.40,.26,.055):K<2.5?(sd<.5?vec3(.20,.060,.035):sd<.8?vec3(.36,.24,.04):vec3(.16,.155,.15)):K<3.5?vec3(.34,.35,.32):vec3(.052,.050,.048);
 if(K>1.5&&K<2.5){a=1.;vec2 f=fract(p/.058)-.5;float dm=1.-smoothstep(.16,.24+px*8.,length(f));pc*=.75+.5*dm*nr+.25*(1.-nr);pc=mix(pc,DIRT,smoothstep(.45,.8,gf(p*2.4))*.6);gN+=f*step(length(f),.24)*1.3*nr;}
 else if(K>2.5&&K<3.5)a*=.62;else if(K>3.5){a=.96;vec2 g=abs(fract(mat2(.76,.65,-.65,.76)*p/vec2(.62,2.4))-.5);pc*=.8+.5*gn(p*7.);pc=mix(pc,vec3(.02),ln((.5-max(g.x,g.y))*.62,.008,px));pc=mix(pc,DIRT,smoothstep(.55,.85,gf(p*1.3))*.55);}
 c=pc*(.82+.3*gn(p*40.));diffuseColor.a=a;`;
// ---------- materials: the shared ones plus our wear layer ----------
function wear(base,name,body,o={}){const m=base.clone(),b0=base.onBeforeCompile,k0=base.customProgramCacheKey;m.name=name;m.polygonOffset=false;Object.assign(m,o);
  m.onBeforeCompile=(s,r)=>{b0.call(base,s,r);Object.assign(s.uniforms,G);s.vertexShader=s.vertexShader.replace('#include <common>','#include <common>\nattribute vec2 st;attribute vec4 aK;varying vec3 gWP,vNormalW;varying vec2 gST;varying vec4 gK;').replace('#include <begin_vertex>','#include <begin_vertex>\ngWP=(modelMatrix*vec4(position,1.)).xyz;gST=st;gK=aK;vNormalW=normal;');
    s.fragmentShader=s.fragmentShader.replace('#include <common>','#include <common>\nvarying vec3 vNormalW;\n'+LIB).replace('#include <normal_fragment_maps>','#include <normal_fragment_maps>\n'+HEAD+body+TAIL)};
  m.customProgramCacheKey=()=>name+(k0?.call(base)??'');return m}
export const GM={};
function materials(){GM.grass=wear(M.gravelG,'g_grass',GRASS,{map:M.grass.map,normalMap:M.grass.normalMap});GM.asphalt=wear(M.asphaltG,'g_asphalt',ASPHALT);GM.concrete=wear(M.concreteG,'g_concrete',CONCRETE,{map:M.asphaltG.map,normalMap:M.asphaltG.normalMap});GM.gravel=wear(M.gravelG,'g_gravel',GRAVEL);GM.paint=wear(M.asphaltG,'g_paint',PAINT,{transparent:true,depthWrite:false,polygonOffset:true,polygonOffsetFactor:-2,polygonOffsetUnits:-4});return[GM.grass,GM.asphalt,GM.concrete,GM.gravel,GM.paint]}
const TILE=[4,5,3,2.5,5];
function geom(P,N,UVs,ST,K,I){const g=new THREE.BufferGeometry(),n=P.length/3;g.setAttribute('position',new THREE.BufferAttribute(P,3));g.setAttribute('normal',new THREE.BufferAttribute(N,N.length/n,N instanceof Int16Array));g.setAttribute('uv',new THREE.BufferAttribute(UVs,2));g.setAttribute('st',new THREE.BufferAttribute(ST,2));g.setAttribute('aK',new THREE.BufferAttribute(K,4));g.setAttribute('color',new THREE.BufferAttribute(new Uint8Array(n*4).fill(255),4,true));g.setIndex(new THREE.BufferAttribute(I,1));return g}
// small builder for hand-made pieces. k = [lift mm, kind, paser, seed]
export class Soup{constructor(tile=3){this.t=tile;this.p=[];this.n=[];this.s=[];this.k=[];this.i=[];this.c=[];this.u=[]}
  v(x,y,z,n,s=0,t=0,k=[0,0,5,0],c=[1,1,1],u=null){this.p.push(x,y,z);this.n.push(...n);this.s.push(s,t);this.k.push(...k);this.c.push(...c);const a=Math.abs(n[0]),b=Math.abs(n[1]);u??=b>.6?[x,z]:a>.6?[z,y]:[x,y];this.u.push(u[0]/this.t,u[1]/this.t);return this.p.length/3-1}
  quad(a,b,c,d,n,k,col,st){const q=[a,b,c,d].map((p,i)=>this.v(...p,n,st?.[i]?.[0],st?.[i]?.[1],k,col));const [A,B,C]=[a,b,c],e=[B[0]-A[0],B[1]-A[1],B[2]-A[2]],f=[C[0]-A[0],C[1]-A[1],C[2]-A[2]],x=(e[1]*f[2]-e[2]*f[1])*n[0]+(e[2]*f[0]-e[0]*f[2])*n[1]+(e[0]*f[1]-e[1]*f[0])*n[2];x>0?this.i.push(q[0],q[1],q[2],q[0],q[2],q[3]):this.i.push(q[0],q[2],q[1],q[0],q[3],q[2])}
  // beam between two points, w wide, h high, y = top
  beam(a,b,w,h,col,k){const dx=b[0]-a[0],dz=b[2]-a[2],L=Math.hypot(dx,dz)||1e-6,nx=-dz/L*w/2,nz=dx/L*w/2,P=(p,s,y)=>[p[0]+nx*s,p[1]+y,p[2]+nz*s];const n1=[nx/(w/2),0,nz/(w/2)],n0=n1.map(v=>-v),d=[dx/L,0,dz/L];
    this.quad(P(a,-1,0),P(b,-1,0),P(b,1,0),P(a,1,0),[0,1,0],k,col);this.quad(P(a,-1,-h),P(b,-1,-h),P(b,1,-h),P(a,1,-h),[0,-1,0],k,col);this.quad(P(a,1,0),P(b,1,0),P(b,1,-h),P(a,1,-h),n1,k,col);this.quad(P(a,-1,0),P(b,-1,0),P(b,-1,-h),P(a,-1,-h),n0,k,col);this.quad(P(a,-1,0),P(a,1,0),P(a,1,-h),P(a,-1,-h),d.map(v=>-v),k,col);this.quad(P(b,-1,0),P(b,1,0),P(b,1,-h),P(b,-1,-h),d,k,col)}
  post(x,y0,y1,z,w,col){const h=w/2;this.beam([x-h,y1,z],[x+h,y1,z],w,y1-y0,col)}
  tube(x,y0,y1,z,r,col,n=14){for(let i=0;i<n;i++){const a=i/n*6.2832,b=(i+1)/n*6.2832,c=[Math.cos(a),0,Math.sin(a)],e=[Math.cos(b),0,Math.sin(b)];this.quad([x+c[0]*r,y0,z+c[2]*r],[x+c[0]*r,y1,z+c[2]*r],[x+e[0]*r,y1,z+e[2]*r],[x+e[0]*r,y0,z+e[2]*r],[(c[0]+e[0])/2,0,(c[2]+e[2])/2],undefined,col)}}
  mesh(scene,mat,{cast=true,far=0}={}){if(!this.i.length)return;const g=new THREE.BufferGeometry();for(const [k,a,s] of [['position',this.p,3],['normal',this.n,3],['uv',this.u,2],['st',this.s,2],['aK',this.k,4],['color',this.c,3]])g.setAttribute(k,new THREE.Float32BufferAttribute(a,s));g.setIndex(this.i);const m=new THREE.Mesh(g,mat);m.castShadow=cast;m.receiveShadow=true;scene.add(m);if(far)track(m,{far});return m}}
async function pixels(url){const b=await (await fetch(url)).blob(),i=await createImageBitmap(b,{colorSpaceConversion:'none',premultiplyAlpha:'none'}),c=document.createElement('canvas');c.width=i.width;c.height=i.height;const g=c.getContext('2d',{willReadFrequently:true});g.drawImage(i,0,0);return g.getImageData(0,0,i.width,i.height)}
export async function build(ctx){
  const {scene}=ctx,B=W.BOUNDS,t0=performance.now();
  const [bin,sp,ip,J]=await Promise.all([fetch('data/ground.bin').then(r=>new Response(r.body.pipeThrough(new DecompressionStream('gzip'))).arrayBuffer()),pixels('data/surface.png'),pixels('data/ginfo.png'),fetch('data/ground.json').then(r=>r.json())]);
  // ---------- exact surfaces for everyone else ----------
  const SW=sp.width,SH=sp.height,CL=new Uint8Array(SW*SH),LF=new Uint8Array(SW*SH);for(let i=0;i<CL.length;i++){CL[i]=sp.data[i*4];LF[i]=sp.data[i*4+1]}
  if(W.surf){W.surf.cls=(x,z)=>{const i=(x-B.x0)*2|0,j=(z-B.z0)*2|0;return x<B.x0||z<B.z0||i>=SW||j>=SH?0:CL[j*SW+i]};W.surf.lift=(x,z)=>{const i=(x-B.x0)*2|0,j=(z-B.z0)*2|0;return x<B.x0||z<B.z0||i>=SW||j>=SH?0:LF[j*SW+i]*.001}}
  const IW=ip.width,IH=ip.height,info=ip.data;const nfo=(x,z,c)=>{const i=Math.min(IW-1,Math.max(0,x-B.x0|0)),j=Math.min(IH-1,Math.max(0,z-B.z0|0));return info[(j*IW+i)*4+c]},roadD=(x,z)=>(nfo(x,z,0)-128)/20;
  for(let j=0;j<IH;j++)for(let i=0;i<IW;i++){const a=(j*2*SW+i*2),b=a+SW;let ok=1,l=0;for(const q of[a,a+1,b,b+1]){const c=CL[q];if(c&&c!=5&&c!=9)ok=0;l=Math.max(l,LF[q])}info[(j*IW+i)*4+3]=ok?1+Math.min(254,l):0} // alpha: 0 = no grass, else lift + 1 mm
  const it=new THREE.DataTexture(new Uint8Array(info.buffer.slice(0)),IW,IH);it.magFilter=it.minFilter=THREE.LinearFilter;it.needsUpdate=true;G.uInfo.value=it;G.uBox.value.set(B.x0,B.z0,B.x1-B.x0,B.z1-B.z0);
  Object.assign(api,{stalls:J.stalls.map(([x,z,yaw,kind])=>({x,z,yaw,kind})),drives:J.drives.map(([x,z,yaw,len,k])=>({x,z,yaw,len,surface:k})),stops:J.stops.map(([x,z,yaw,s,road])=>({x,z,yaw,signal:!!s,road})),doors:J.doors,field:J.field,roadD});
  for(const k in J.doors)W.D.buildings[k].door=J.doors[k];for(const [i,w] of J.fix.roads)W.D.roads[i].w=w;
  const br=J.fix.bridges.map(([i,f])=>{const b=W.D.bridges[i],full={...b,...f};Object.assign(b,f);if(f.mid){const c={k:b.k,n:b.n,a:f.a,b:f.mid.slice(0,2),w:f.w,ya:f.ya,yb:f.mid[2]};b.a=c.b;b.ya=c.yb;W.DECKS.push(c)}delete b.mid;return full});
  // height above height() of the top of the rails: level with the pavement at crossings
  api.railTop=(x,z)=>.045+.195*ss(.3,6,roadD(x,z));
  // ---------- the baked floor ----------
  const mats=materials(),dv=new DataView(bin),hl=dv.getUint32(0,true),H=JSON.parse(new TextDecoder().decode(new Uint8Array(bin,4,hl))),o0=4+hl;let c=0;const tiles=[];
  for(const [mat,ox,oz,n,ni,big,a,b,s,t,k,ix] of H.tiles){const X=new Uint16Array(bin,o0+a,n),Z=new Uint16Array(bin,o0+b,n),S=new Uint16Array(bin,o0+s,n),T=new Int16Array(bin,o0+t,n),K=new Uint8Array(bin.slice(o0+k,o0+k+n*4)),I=big?new Uint32Array(bin.slice(o0+ix,o0+ix+ni*4)):new Uint16Array(bin.slice(o0+ix,o0+ix+ni*2));
    const P=new Float32Array(n*3),N=new Int16Array(n*4),Q=new Float32Array(n*2),ST=new Float32Array(n*2),tl=TILE[mat];
    for(let i=0;i<n;i++){const x=ox+X[i]/256,z=oz+Z[i]/256,dx=height(x-1,z)-height(x+1,z),dz=height(x,z-1)-height(x,z+1),L=32767/Math.hypot(dx,2,dz);P[i*3]=x;P[i*3+1]=height(x,z)+K[i*4]*.001;P[i*3+2]=z;N[i*4]=dx*L;N[i*4+1]=2*L;N[i*4+2]=dz*L;Q[i*2]=x/tl;Q[i*2+1]=z/tl;ST[i*2]=S[i]/32;ST[i*2+1]=T[i]/256}
    const m=new THREE.Mesh(geom(P,N,Q,ST,K,I),mats[mat]);m.receiveShadow=true;m.matrixAutoUpdate=false;m.name='ground'+mat;if(mat==4)m.renderOrder=1;m.geometry.computeBoundingSphere();const q=m.geometry.boundingSphere;tiles.push([m,q.center.x,q.center.z,q.radius,mat==4?.45:1]);scene.add(m);if(++c%24==0)await tick()}
  curbs(scene,bin,o0,H.faces);await tick();underlay(scene);outskirts(scene);rails(scene,roadD);await tick();for(const b of br)b.k=='rail'?railBridge(scene,b):roadBridge(scene,b);footBridges(scene,J);
  buildRiver(ctx);const blades=grass(scene,it);
  let season='',far=900,nf=0;const S={summer:[.05,.12],spring:[.18,.25],fall:[1,.9],winter:[.55,1]};
  console.info?.('ground build',Math.round(performance.now()-t0),'ms');
  return Object.assign(api,{update(dt,now,f){const a=ctx.atmo;if(a&&a.season!==season){season=a.season;[G.uFall.value,G.uDead.value]=S[season]??S.fall}const cp=ctx.cam.position;if(nf++%8==0)for(const [m,x,z,r,k] of tiles)m.visible=Math.hypot(x-cp.x,z-cp.z)-r<(far+Math.max(0,cp.y-20)*6)*k;blades.u.uC.value.set(ctx.cam.position.x,ctx.cam.position.z);blades.mesh.visible=ctx.cam.position.y-height(ctx.cam.position.x,ctx.cam.position.z)<16},
    setQuality(q){far=[380,600,900][q];G.uDet.value=q?1:0;blades.mesh.geometry.instanceCount=[2500,7000,14000][q]}})}
// upright faces of the curbs, from the gutter to the top, with a worn rounded lip
function curbs(scene,bin,o0,[n,a,b,l]){const F=new Float32Array(bin.slice(o0+a,o0+a+n*16)),N=new Int8Array(bin,o0+b,n*2),L=new Uint8Array(bin,o0+l,n*2),cells=new Map();for(let i=0;i<n;i++){const k=Math.floor(F[i*4]/160)+','+Math.floor(F[i*4+1]/160);(cells.get(k)??cells.set(k,[]).get(k)).push(i)}
  for(const ids of cells.values()){const m=ids.length,P=new Float32Array(m*18),Nn=new Float32Array(m*18),Q=new Float32Array(m*12),S=new Float32Array(m*12),K=new Uint8Array(m*24),I=new Uint32Array(m*12);ids.forEach((i,q)=>{const nx=N[i*2]/127,nz=N[i*2+1]/127;for(let e=0;e<2;e++){const x=F[i*4+e*2],z=F[i*4+e*2+1],h=height(x,z),top=L[i*2+e]*.001,s=(Math.abs(nx)>Math.abs(nz)?z:x)+2000;for(let r=0;r<3;r++){const v=q*6+e*3+r,y=[-.03,Math.max(0,top-.03),top][r],in_=r==2?.03:0;P.set([x-nx*in_,h+y,z-nz*in_],v*3);const w=r==2?.75:0,g=Math.hypot(1-w*.35,w);Nn.set([nx*(1-w*.35)/g,w/g,nz*(1-w*.35)/g],v*3);Q.set([s/3,y/3],v*2);S.set([s,0],v*2);K.set([Math.max(0,y*1000),1,5,(i>>4)&255],v*4)}}
      const v=q*6,[ax,az,bx,bz]=F.subarray(i*4,i*4+4),flip=(bx-ax)*nz-(bz-az)*nx>0;for(let r=0;r<2;r++){const A=v+r,B=v+3+r,C=v+4+r,E=v+1+r;I.set(flip?[A,B,C,A,C,E]:[A,C,B,A,E,C],q*12+r*6)}});
    const ms=new THREE.Mesh(geom(P,Nn,Q,S,K,I),GM.concrete);ms.receiveShadow=true;ms.name='curbface';scene.add(ms);track(ms,{far:330})}}
// plain earth just below everything: hides hairline seams and stands in for the floor far away
function underlay(scene){const B=W.BOUNDS,m=172,S=new Soup(4),st=12,nx=Math.ceil((B.x1-B.x0+2*m)/st),nz=Math.ceil((B.z1-B.z0+2*m)/st);for(let j=0;j<=nz;j++)for(let i=0;i<=nx;i++){const x=B.x0-m+i*st,z=B.z0-m+j*st;let h=1e9;for(let a=-1;a<2;a++)for(let b=-1;b<2;b++)h=Math.min(h,height(x+a*6,z+b*6),height(x+a*12,z+b*12));S.v(x,h-.09,z,[0,1,0],0,0,[0,0,5,0])}for(let j=0;j<nz;j++)for(let i=0;i<nx;i++){const a=j*(nx+1)+i;S.i.push(a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2)}const g=S.mesh(scene,GM.grass,{cast:false});g.name='underlay';g.frustumCulled=false;g.renderOrder=3}
// low land past the edge of the map
function outskirts(scene){const B=W.BOUNDS,m=168,x0=B.x0-m,x1=B.x1+m,z0=B.z0-m,z1=B.z1+m,R=[[],[],[],[]],per=[];for(let x=x0;x<x1;x+=24)per.push([x,z0]);for(let z=z0;z<z1;z+=24)per.push([x1,z]);for(let x=x1;x>x0;x-=24)per.push([x,z1]);for(let z=z1;z>z0;z-=24)per.push([x0,z]);
  const S=new Soup(4),cx=(x0+x1)/2,cz=(z0+z1)/2,n=per.length,rows=[1,1.12,1.4,2.1,4];rows.forEach(f=>per.forEach(([x,z])=>{const h=height(x,z),k=Math.min(1,(f-1)*2.2);S.v(cx+(x-cx)*f,h*(1-k)+(x<cx?6:-2)*k-.05-(f>1?.3:0),cz+(z-cz)*f,[0,1,0])}));for(let r=0;r<rows.length-1;r++)for(let i=0;i<n;i++){const a=r*n+i,b=r*n+(i+1)%n;S.i.push(a,a+n,b,b,a+n,b+n)}const g=S.mesh(scene,GM.grass,{cast:false});g.geometry.computeVertexNormals();if(g.geometry.attributes.normal.getY(0)<0){const ix=g.geometry.index.array;for(let i=0;i<ix.length;i+=3)[ix[i],ix[i+1]]=[ix[i+1],ix[i]];g.geometry.computeVertexNormals()}g.frustumCulled=false}
// ---------- railroad ----------
function rails(scene,roadD){const B=W.BOUNDS,ties=[],R=W.rng(9),box=new THREE.BoxGeometry(2.6,.17,.23,1,1,1);const col=new Float32Array(72);for(let i=0;i<72;i+=3)col.set([.42,.36,.31],i);box.setAttribute('color',new THREE.BufferAttribute(col,3));{const u=box.attributes.uv,p=box.attributes.position;for(let i=0;i<u.count;i++)u.setXY(i,p.getZ(i)/1.2,p.getX(i)/1.2)}kit.g_tie=[{mat:'wood',geo:box}];
  const cells=new Map(),G2=.7175+.035;for(const line of W.D.rail){let acc=0;for(let q=0;q<line.length-1;q++){const a=line[q],b=line[q+1],L=Math.hypot(b[0]-a[0],b[1]-a[1]);if(L<.01)continue;const dx=(b[0]-a[0])/L,dz=(b[1]-a[1])/L,ang=Math.atan2(dx,dz),at=s=>[a[0]+dx*s,a[1]+dz*s],inb=(x,z)=>x>B.x0-160&&x<B.x1+160&&z>B.z0-160&&z<B.z1+160;
    for(;acc<L;acc+=.56){const [x,z]=at(acc);if(!inb(x,z))continue;const d=roadD(x,z),y=railY(x,z);if(d<.5)continue;ties.push({x:x+(R()-.5)*.05,z:z+(R()-.5)*.05,y:y-.205,r:ang+(R()-.5)*.035,rz:(R()-.5)*.02,sx:.97+R()*.06})}acc-=L;
    const n=Math.ceil(L/2.5);let pv=null;for(let i=0;i<=n;i++){const s=L*i/n,[x,z]=at(s);if(!inb(x,z)){pv=null;continue}const y=railY(x,z),k=Math.floor(x/160)+','+Math.floor(z/160);if(pv){const C=cells.get(k)??cells.set(k,[new Soup(2),new Soup(1)]).get(k);for(const sd of[-G2,G2]){const o=[-dz*sd,dx*sd],A=[pv[0]+o[0]-dx*.02,pv[1],pv[2]+o[1]-dz*.02],E=[x+o[0]+dx*.02,y,z+o[1]+dz*.02];C[0].beam([A[0],A[1]-.004,A[2]],[E[0],E[1]-.004,E[2]],.07,.045,[.62,.56,.52]);C[0].beam([A[0],A[1]-.045,A[2]],[E[0],E[1]-.045,E[2]],.018,.09,[.5,.45,.42]);C[0].beam([A[0],A[1]-.118,A[2]],[E[0],E[1]-.118,E[2]],.14,.015,[.5,.44,.4]);const w=.024,nx=-dz*w,nz=dx*w;C[1].quad([A[0]-nx,A[1],A[2]-nz],[E[0]-nx,E[1],E[2]-nz],[E[0]+nx,E[1],E[2]+nz],[A[0]+nx,A[1],A[2]+nz],[0,1,0],undefined,[.62,.62,.64])}}pv=[x,y,z]}}}
  place(scene,'g_tie',ties,{cell:150,max:260,shadow:false});for(const [a,b] of cells.values()){a.mesh(scene,M.rust,{cast:false,far:380});b.mesh(scene,M.metal,{cast:false,far:700})}}
function railY(x,z){for(const d of W.DECKS)if(d.k=='rail'){const q=W.deckY(d,x,z,.2);if(q!==null)return q+.14}return height(x,z)+api.railTop(x,z)}
// ---------- bridges ----------
const CON=[.86,.84,.80],CON2=[.66,.64,.60],STEEL=[.115,.135,.125];
function roadBridge(scene,b){const L=Math.hypot(b.b[0]-b.a[0],b.b[1]-b.a[1]),dx=(b.b[0]-b.a[0])/L,dz=(b.b[1]-b.a[1])/L,nx=-dz,nz=dx,ms=b.mid?Math.hypot(b.mid[0]-b.a[0],b.mid[1]-b.a[1]):0,Y=s=>b.mid?(s<ms?b.ya+(b.mid[2]-b.ya)*s/ms:b.mid[2]+(b.yb-b.mid[2])*(s-ms)/(L-ms)):b.ya+(b.yb-b.ya)*s/L,P=(s,t,y=0)=>[b.a[0]+dx*s+nx*t,Y(s)+y,b.a[1]+dz*s+nz*t];
  const A=new Soup(5),C=new Soup(3),S=new Soup(2),T=new Soup(1),R=new Soup(2),hw=b.road/2,w=b.w/2,up=[0,1,0],o=[nx,0,nz],i_=[-nx,0,-nz],kind=b.n=='Michigan'?3:1,pa=b.n=='Forest'?4:6,st=[0];for(let s=Math.min(2,ms||2);s<L-1;s+=4)st.push(s);if(ms)st.push(ms);st.push(L);st.sort((a,c)=>a-c);const lip=.13;
  for(let q=0;q<st.length-1;q++){const a=st[q],e=st[q+1];if(e-a<.05)continue;for(let k=0;k<4;k++){const t0=-hw+k*hw/2,t1=t0+hw/2;A.quad(P(a,t0),P(e,t0),P(e,t1),P(a,t1),up,[20,kind,pa,40],[1,1,1],[[a,t0],[e,t0],[e,t1],[a,t1]])}
    for(const g of[-1,1]){const n=g>0?o:i_,m=g>0?i_:o;C.quad(P(a,g*hw,lip),P(e,g*hw,lip),P(e,g*(w-.38),lip),P(a,g*(w-.38),lip),up,[150,0,5,60],CON,[[a,0],[e,0],[e,.8],[a,.8]]);C.quad(P(a,g*hw,lip),P(e,g*hw,lip),P(e,g*hw,-.02),P(a,g*hw,-.02),m,[60,1,5,9],CON2,[[a,0],[e,0],[e,0],[a,0]])}}
  const Cp=new Soup(3);for(const g of[-1,1]){const t=g*(w-.19);for(let q=0;q<st.length-1;q++){const a=st[q],e=st[q+1];Cp.beam(P(a,t,.62),P(e,t,.62),.36,1.28,CON);Cp.beam(P(a,t+g*.06,-.52),P(e,t+g*.06,-.52),.52,.12,CON2);
      for(const y of[.86,1.10])S.beam(P(a,t,y),P(e,t,y),.07,.07,STEEL)}for(let s=.4;s<L;s+=2.35){const p=P(s,t,1.12);S.post(p[0],p[1]-.52,p[1],p[2],.09,STEEL)}
    for(let s=0;s<L;s+=8){const e=Math.min(L,s+8),y=Y((s+e)/2),q=[P(s,g*(w-.40)),P(e,g*(w-.40)),P(e,g*(w+.05)),P(s,g*(w+.05))].map(p=>[p[0],p[2]]);addPoly(q,y-1.2,y+1.35)}}
  // girders and the underside
  for(let g=0;g<5;g++){const t=(g/4-.5)*(b.w-1.8);R.beam(P(.5,t,-.32),P(ms||L/2,t,-.32),.30,.86,[.34,.36,.33]);R.beam(P(ms||L/2,t,-.32),P(L-.5,t,-.32),.30,.86,[.34,.36,.33])}
  Cp.quad(P(0,-w+.1,-.33),P(L,-w+.1,-.33),P(L,w-.1,-.33),P(0,w-.1,-.33),[0,-1,0],undefined,CON2);
  // piers in the water
  for(const f of L>60?[.36,.68]:[.5]){const s=L*f,y=Y(s)-1.15;for(const g of[-1,0,1]){const p=P(s,g*(b.w/2-1.9));Cp.tube(p[0],-9,y,p[2],.62,CON2);}const q=P(s,-w+.7),r=P(s,w-.7);Cp.beam([q[0],y+.02,q[2]],[r[0],y+.02,r[2]],1.15,.75,CON2)}
  A.mesh(scene,GM.asphalt,{cast:false});C.mesh(scene,GM.concrete,{cast:false});Cp.mesh(scene,M.concrete);S.mesh(scene,M.trim,{far:320});R.mesh(scene,M.trim);
  for(const s of[0,L]){const g=s?1:-1;for(const t of[-w+.19,w-.19]){const p=P(s-g*.2,t);const Q=new Soup(3);Q.post(p[0],p[1]-1.4,p[1]+1.16,p[2],.5,CON);Q.mesh(scene,M.concrete,{far:320})}}}
function railBridge(scene,b){const L=Math.hypot(b.b[0]-b.a[0],b.b[1]-b.a[1]),dx=(b.b[0]-b.a[0])/L,dz=(b.b[1]-b.a[1])/L,nx=-dz,nz=dx,P=(s,t,y=0)=>[b.a[0]+dx*s+nx*t,b.ya+(b.yb-b.ya)*s/L+y,b.a[1]+dz*s+nz*t],R=new Soup(2),C=new Soup(3),T=new Soup(1.2),rc=[.55,.46,.40];
  for(const t of[-2.35,2.35]){R.beam(P(0,t,.95),P(L,t,.95),.09,2.1,rc);R.beam(P(0,t,1.0),P(L,t,1.0),.42,.06,rc);R.beam(P(0,t,-1.1),P(L,t,-1.1),.42,.06,rc);for(let s=1;s<L;s+=1.6){const p=P(s,t*.955),q=P(s,t*1.045);R.beam([p[0],p[1]+.94,p[2]],[q[0],q[1]+.94,q[2]],.07,2.0,rc)}for(let s=0;s<L;s+=8){const e=Math.min(L,s+8),q=[P(s,t-.2),P(e,t-.2),P(e,t+.2),P(s,t+.2)].map(p=>[p[0],p[2]]);addPoly(q,-1.5,1.4)}}
  for(let s=.2;s<L;s+=.42){const p=P(s,-2.1,-.02),q=P(s,2.1,-.02);T.beam(p,q,.24,.22,[.36,.31,.27])}for(const f of[.02,.5,.98]){const q=P(L*f,-3),r=P(L*f,3);C.beam([q[0],q[1]-1.15,q[2]],[r[0],r[1]-1.15,r[2]],1.6,8,CON2)}
  R.mesh(scene,M.rust);C.mesh(scene,M.stone);T.mesh(scene,M.wood,{far:260})}
// weathered timber footbridges on steel beams: the three-legged Tridge and the smaller park crossings
function footBridges(scene,J){const T=new Soup(1.2),S=new Soup(2),C=new Soup(3),R=W.rng(31),wood=()=>{const v=.62+R()*.26;return[v,v*.95,v*.88]},Wd=2.5;
  const leg=(pts,ya,yb,skip0=0)=>{const l=[0];for(let i=1;i<pts.length;i++)l.push(l[i-1]+Math.hypot(pts[i][0]-pts[i-1][0],pts[i][1]-pts[i-1][1]));const L=l.at(-1),yy=s=>ya+(yb-ya)*s/L;for(let i=0;i<pts.length-1;i++){const a=pts[i],b=pts[i+1],n=l[i+1]-l[i];if(n<.05)continue;const dx=(b[0]-a[0])/n,dz=(b[1]-a[1])/n,nx=-dz,nz=dx,P=(s,t,y)=>[a[0]+dx*s+nx*t,yy(l[i]+s)+y,a[1]+dz*s+nz*t];
      W.DECKS.push({k:'foot',a:[...a],b:[...b],w:Wd,ya:yy(l[i]),yb:yy(l[i+1])});for(let s=.07;s<n;s+=.148){const j=(R()-.5)*.05;T.beam(P(s,-Wd/2+j,(R()-.5)*.008),P(s,Wd/2+j,(R()-.5)*.008),.137,.045,wood())}
      for(const g of[-1,1]){S.beam(P(0,g*.85,-.05),P(n,g*.85,-.05),.16,.42,[.20,.16,.13]);const t=g*(Wd/2-.06);const s0=i==0?skip0:0;if(n-s0<.4)continue;for(let s=s0+.1;s<n;s+=1.75){const p=P(s,t,0);T.post(p[0],p[1]-.3,p[1]+1.12,p[2],.095,wood())}const e=P(n-.05,t,0);T.post(e[0],e[1]-.3,e[1]+1.12,e[2],.095,wood());T.beam(P(s0,t,1.16),P(n,t,1.16),.14,.04,wood());for(const y of[.2,.42,.64,.86,1.06])T.beam(P(s0,t-g*.055,y),P(n,t-g*.055,y),.035,.085,wood());
        for(let s=s0;s<n;s+=8){const e=Math.min(n,s+8),q=[P(s,t-.06,0),P(e,t-.06,0),P(e,t+.06,0),P(s,t+.06,0)].map(p=>[p[0],p[2]]);const y=yy(l[i]+s);addPoly(q,y-.6,y+1.2)}}
      for(let s=6;s<n;s+=11){for(const g of[-.85,.85]){const p=P(s,g,-.4);if(height(p[0],p[2])<p[1]-.7)C.tube(p[0],-9,p[1],p[2],.17,[.55,.52,.48],10)}}}};
  // walk outward along a line until firm, fairly level bank
  const shore=(pts,s0,dir)=>{const l=[0];for(let i=1;i<pts.length;i++)l.push(l[i-1]+Math.hypot(pts[i][0]-pts[i-1][0],pts[i][1]-pts[i-1][1]));const at=s=>{let i=1;while(i<l.length-1&&l[i]<s)i++;const f=(s-l[i-1])/(l[i]-l[i-1]);return[pts[i-1][0]+(pts[i][0]-pts[i-1][0])*f,pts[i-1][1]+(pts[i][1]-pts[i-1][1])*f]};let s=s0;for(;s>0&&s<l.at(-1);s+=dir*.5){const h=height(...at(s)),g=height(...at(Math.min(l.at(-1),Math.max(0,s+dir*2))));if(h>-4.75&&g-h<.55)break}s=Math.min(l.at(-1),Math.max(0,s));return{s,p:at(s),y:height(...at(s))+.09,l,at}};
  const hub=[-142.62,32.59],hy=-3.45,cut=(pts)=>{const e=shore(pts,2,1);const o=[pts[0]];for(let i=1;i<pts.length;i++)if(e.l[i]<e.s-.3)o.push(pts[i]);o.push(e.p);leg(o,hy,e.y,2.35)};
  const lines=J.foot,has=(l,p)=>l.some(q=>Math.hypot(q[0]-p[0],q[1]-p[1])<.3);cut([hub,[-141.36,9.33],[-140.4,-8.24],[-139.19,-54.32]]);cut([hub,[-140.1,32.45],[-98.77,31.78]]);cut([hub,[-146.92,35.2],[-172.18,53.44],[-172.93,56]]);
  {const n=6,r=3.05;for(let i=0;i<20;i++){const z=-r+(i+.5)*r/10,h=Math.sqrt(r*r-z*z);T.beam([hub[0]-h,hy+.004,hub[1]+z],[hub[0]+h,hy+.004,hub[1]+z],.29,.05,wood())}W.DECKS.push({k:'foot',a:[hub[0]-2.7,hub[1]],b:[hub[0]+2.7,hub[1]],w:5.2,ya:hy,yb:hy});C.tube(hub[0],-9.5,hy-.45,hub[1],1.1,CON2,20);C.tube(hub[0],hy-.75,hy-.06,hub[1],2.2,CON2,20);
    const dirs=[[1.2,-23.3],[2.5,-.1],[-4.3,2.6]].map(d=>Math.atan2(d[1],d[0]));for(let i=0;i<36;i++){const a=i/36*6.2832,b=(i+1)/36*6.2832,m=(a+b)/2;if(dirs.some(d=>Math.abs(Math.atan2(Math.sin(m-d),Math.cos(m-d)))<.47))continue;const A=[hub[0]+Math.cos(a)*r,hy,hub[1]+Math.sin(a)*r],B=[hub[0]+Math.cos(b)*r,hy,hub[1]+Math.sin(b)*r],up=(p,y)=>[p[0],p[1]+y,p[2]];T.beam(up(A,1.16),up(B,1.16),.14,.04,wood());for(const y of[.2,.42,.64,.86,1.06])T.beam(up(A,y),up(B,y),.035,.085,wood());if(i%2==0)T.post(A[0],hy-.3,hy+1.12,A[2],.095,wood());addPoly([[A[0],A[2]],[B[0],B[2]],[B[0]*1.0+Math.cos(b)*.12,B[2]+Math.sin(b)*.12],[A[0]+Math.cos(a)*.12,A[2]+Math.sin(a)*.12]],hy-.5,hy+1.2)}}
  for(const pts of lines){if(has(pts,[-142.62,32.59])||has(pts,[-142.22,25.14])||has(pts,[-139.19,-54.32])||has(pts,[-150.08,519.97]))continue;const l=[0];for(let i=1;i<pts.length;i++)l.push(l[i-1]+Math.hypot(pts[i][0]-pts[i-1][0],pts[i][1]-pts[i-1][1]));let lo=-1,hi=0;const e=shore(pts,0,1);for(let s=0;s<l.at(-1);s+=.5)if(height(...e.at(s))<-5.8){if(lo<0)lo=s;if(s-hi<9||hi==0)hi=s}if(lo<0)continue;const A=shore(pts,lo,-1),B=shore(pts,hi,1),o=[A.p];for(let i=0;i<pts.length;i++)if(l[i]>A.s+.4&&l[i]<B.s-.4)o.push(pts[i]);o.push(B.p);leg(o,A.y,B.y)}
  T.mesh(scene,M.wood,{far:420});S.mesh(scene,M.rust,{far:500});C.mesh(scene,M.concrete)}
// ---------- grass blades around the camera ----------
function grass(scene,info){const RAD=16,g=new THREE.InstancedBufferGeometry(),p=[],h=[],ix=[],R=W.rng(5);for(let b=0;b<10;b++){const a=R()*6.28,x=(R()-.5)*.30,z=(R()-.5)*.30,w=.0045+R()*.0045,H=.45+R()*.65,l=.12+R()*.40,c=Math.cos(a),s=Math.sin(a),k=p.length/3;p.push(x-c*w,0,z-s*w,x+c*w,0,z+s*w,x+c*w*.7-s*l*.35,H*.6,z+s*w*.7+c*l*.35,x-c*w*.7-s*l*.35,H*.6,z-s*w*.7+c*l*.35,x-s*l,H*(1-l*.5),z+c*l);h.push(0,0,.55,.55,1);ix.push(k,k+1,k+2,k,k+2,k+3,k+3,k+2,k+4)}
  g.setAttribute('position',new THREE.Float32BufferAttribute(p,3));g.setAttribute('t',new THREE.Float32BufferAttribute(h,1));g.setIndex(ix);const N=14000,o=new Float32Array(N*3);for(let i=0;i<N;i++){o[i*3]=R()*RAD*2;o[i*3+1]=R()*RAD*2;o[i*3+2]=R()}g.setAttribute('off',new THREE.InstancedBufferAttribute(o,3));g.instanceCount=N;
  const u={uC:{value:new THREE.Vector2()},uInfo:G.uInfo,uBox:G.uBox,uDead:G.uDead,uH:{value:HT.tex},uHB:{value:HT.box}},m=new THREE.MeshStandardMaterial({roughness:.95,side:THREE.DoubleSide});m.name='blades';
  m.onBeforeCompile=s=>{Object.assign(s.uniforms,U,u);s.vertexShader=s.vertexShader.replace('#include <common>',`#include <common>
   attribute float t;attribute vec3 off;uniform vec2 uC;uniform vec4 uBox,uHB;uniform sampler2D uInfo,uH;uniform float uTime,uWind,uSnow,uDead;varying float vT,vR,vG;
   float h2(vec2 p){vec3 q=fract(vec3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}float vn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h2(i),h2(i+vec2(1,0)),f.x),mix(h2(i+vec2(0,1)),h2(i+vec2(1,1)),f.x),f.y);}`)
   .replace('#include <beginnormal_vertex>','vec3 objectNormal=vec3(0.,1.,0.);').replace('#include <begin_vertex>',`vec2 w=off.xy+floor((uC-off.xy)/${(RAD*2).toFixed(1)}+.5)*${(RAD*2).toFixed(1)};vec4 k=texelFetch(uInfo,ivec2(clamp((w-uBox.xy)/uBox.zw,0.,.9999)*vec2(textureSize(uInfo,0))),0);float gy=texture2D(uH,(w-uHB.xy)/uHB.zw).r,li=max(0.,k.a*255.-1.)*.001;
   float d=distance(w,uC)/${RAD.toFixed(1)},pt=vn(w*.55)*.6+vn(w*2.3)*.4,ed=1.-smoothstep(.0,.9,(k.g*255.-128.)/20.);float sc=step(.002,k.a)*step(-5.6,gy)*(1.-smoothstep(.55,1.,d))*(.045+.085*off.z*off.z+.13*smoothstep(.55,.85,pt)+.06*ed*off.z)*smoothstep(.22,.42,pt+.1*ed)*(1.-.75*uSnow);vT=t;vR=off.z;vG=vn(w*.33+5.);
   float a=off.z*6.28*7.;vec3 q=position;q.xz=mat2(cos(a),-sin(a),sin(a),cos(a))*q.xz;q.y*=sc;q.xz*=step(.012,sc)*(.75+sc*2.2);float wv=sin(uTime*1.7+w.x*.35+w.y*.22)+.5*sin(uTime*3.9+w.x*1.1);q.x+=wv*uWind*.07*t*t*sc*5.;vec3 transformed=vec3(w.x,gy+li-.006,w.y)+q;`);
   s.fragmentShader=s.fragmentShader.replace('#include <common>','#include <common>\nvarying float vT,vR,vG;uniform float uSnow,uDay,uDead;').replace('#include <map_fragment>','vec3 lv=mix(vec3(.050,.066,.020),vec3(.125,.150,.048),vT),dd=mix(vec3(.105,.080,.042),vec3(.275,.225,.130),vT);vec3 g=mix(lv,dd,clamp(uDead*(.10+.9*fract(vR*7.7)+.5*(vG-.5)),0.,1.))*(.75+.45*fract(vR*13.3));diffuseColor.rgb=mix(g,vec3(.80,.83,.88),uSnow*.6*vT);').replace('#include <normal_fragment_begin>','vec3 normal=normalize((viewMatrix*vec4(0.,1.,0.,0.)).xyz);vec3 nonPerturbedNormal=normal;')};
  const q=new THREE.Mesh(g,m);q.frustumCulled=false;q.receiveShadow=true;scene.add(q);return{mesh:q,u}}
