# Reusable pieces, each at the origin facing north (+y): houses, trees, vehicles, people, street furniture.
import sys, json, math, random; sys.path.insert(0,'tools')
from geo import *; from arch import *
reset(); F=bpy.data.fonts.load(__import__('os').path.abspath('tools/fonts/abril.ttf')); META={}
def obj(name): 
    g=G(); return g, (lambda: g.objects(name))
def houseL(g,kind):
    T=(.86,.85,.80); W,D={'gable':(7.4,10.5),'four':(8.8,9.2),'cot':(8.2,8.2),'ell':(8.0,11.5),'side':(10,7.6),'brickh':(9,10)}[kind]; st=1 if kind=='cot' else 2; fz=.75; fh=2.95; H=fz+fh*st; wm='brick' if kind=='brickh' else 'siding'; x0,x1,y0,y1=-W/2,W/2,-D/2,D/2
    g.box(wm,x0,y0,-1,x1,y1,H,skip='d')
    for rot,x,y,L in ((0,x0,y0,W),(math.pi/2,x1,y0,D),(math.pi,x1,y1,W),(-math.pi/2,x0,y1,D)):
        g.push(x,y,0,rot); n=max(2,int(L/2.7))
        for f in range(st):
            for i in range(n): xm=L*(i+.5)/n; z=fz+f*fh; g.poly('trim',[(xm-.6,-.02,z+.6),(xm+.6,-.02,z+.6),(xm+.6,-.02,z+2.6),(xm-.6,-.02,z+2.6)],T); g.poly('trim',[(xm-.42,-.05,z+.8),(xm+.42,-.05,z+.8),(xm+.42,-.05,z+2.4),(xm-.42,-.05,z+2.4)],(.07,.08,.09))
        g.pop()
    p0,p1=(x0,x1) if kind in('four','ell','cot') else (0,x1); g.poly('shingle',[(p0-.3,y0-2.45,fz+2.65),(p1+.3,y0-2.45,fz+2.65),(p1+.3,y0,fz+3.4),(p0-.3,y0,fz+3.4)]); g.box('trim',p0,y0-2.1,-.6,p1,y0,fz,(.45,.45,.43)); [g.cbox('trim',x,y0-1.95,fz,.18,.18,2.5,T) for x in(p0+.1,p1-.1)]
    if kind in('four','brickh'): hip(g,x0,x1,y0,y1,H,2.5,trim=T)
    elif kind=='side': gable(g,x0,x1,y0,y1,H,D*.4,axis='x',trim=T)
    else: gable(g,x0,x1,y0,y1,H,W*.42,trim=T)
# houses (fronts face south in Blender, i.e. +z in the world)
META['house']={}
for i,k in enumerate(['gable','four','cot','ell','side','brickh']): g,d=obj(f'house{i}'); META['house'][i]=house(g,40+i,k); d(); g,d=obj(f'house{i}L'); houseL(g,k); d()
def _pad(): pass
# trees ------------------------------------------------------------------
def tree(name,seed,H,spread,leaf,ncard,csize,fork=.32,br=3):
    g,d=obj(name); gl,dl=obj(name+'L'); r=np.random.default_rng(seed); tips=[]
    def grow(p,dirn,L,rad,lv):
        n=5 if lv==0 else 4; pts=[p]; dd=dirn.copy()
        for i in range(n): dd=dd+r.normal(0,.10 if lv==0 else .17,3)+np.array([0,0,.06 if lv else .03]); dd/=np.linalg.norm(dd); pts.append(pts[-1]+dd*L/n)
        e=rad*(.62 if lv==0 else .45); (gl.tube('bark',[pts[0],pts[-1]],[rad,e],4) if lv<2 else None); g.tube('bark',pts,np.linspace(rad*(1.0),e,n+1),[9,6,4,3][min(lv,3)])
        if lv>=2: tips.extend([pts[-1],pts[-2]])
        if lv<br:
            m=[6,4,3][lv]
            for i in range(m):
                t=1 if i==0 else r.uniform(.45,1.0); q=pts[int(round(t*n))]; a=2*math.pi*(i/m)+r.uniform(-.5,.5)+lv; el=r.uniform(.45,.95) if lv==0 else r.uniform(.4,1.0)
                nd=np.array([math.cos(a)*math.sin(el)*spread,math.sin(a)*math.sin(el)*spread,math.cos(el)]); nd=nd*.75+dd*.35; nd/=np.linalg.norm(nd); grow(q,nd,L*r.uniform(.55,.78)*(1.15 if lv==0 else 1),e*(.95 if i==0 else .72),lv+1)
    base=[(0,0,-.5),(0,0,.25)]; tr=H*.021+.05; g.lathe('bark',[(tr*1.9,-.4),(tr*1.35,.1),(tr*1.04,.7)],9); grow(np.array([0,0,.5]),np.array([0,0,1.]),H*fork,tr,0)
    T=np.array(tips); idx=r.integers(0,len(T),ncard); C=T.mean(0)
    for q_,j in enumerate(idx):
        p=T[j]+r.normal(0,csize*.17,3); s=csize*r.uniform(.75,1.2); p[2]=max(p[2],3.2+s*.42); n=(p-C)+r.normal(0,1.6,3); n/=np.linalg.norm(n); u=np.cross(n,[0,0,1]); u/=np.linalg.norm(u)+1e-6; v=np.cross(n,u); a=r.random()*6.28; u,v=u*math.cos(a)+v*math.sin(a),v*math.cos(a)-u*math.sin(a); sh=.62+.38*min(1,np.linalg.norm((p-C)/[spread*H*.34,spread*H*.34,H*.3])); c=(sh*r.uniform(.9,1.1),sh,sh*r.uniform(.9,1.05))
        g.poly(leaf,[p-u*s/2-v*s/2,p+u*s/2-v*s/2,p+u*s/2+v*s/2,p-u*s/2+v*s/2],c,[(0,0),(1,0),(1,1),(0,1)])
        if q_%4==0: s*=1.75; gl.poly(leaf,[p-u*s/2-v*s/2,p+u*s/2-v*s/2,p+u*s/2+v*s/2,p-u*s/2+v*s/2],c,[(0,0),(1,0),(1,1),(0,1)])
    d(); dl(); META[name]=dict(c=[float(C[0]),float(C[2]),float(-C[1])])
tree('tree0',3,13,1.0,'leaf_maple',330,2.5); tree('tree1',8,11,.85,'leaf_oval',300,2.2); tree('tree2',15,17,1.05,'leaf_oval',420,2.9,.30); tree('tree3',21,7,.95,'leaf_maple',190,1.7,.27)
g,d=obj('bush'); r=np.random.default_rng(5)
for i in range(26): p=np.array([r.normal(0,.42),r.normal(0,.42),r.uniform(.25,.95)]); a=r.random()*3.14; s=r.uniform(.8,1.15); u=np.array([math.cos(a),math.sin(a),0])*s/2; v=np.array([r.normal(0,.25),r.normal(0,.25),1])*s/2; g.poly('leaf_oval',[p-u-v,p+u-v,p+u+v,p-u+v],(.8,.85,.8),[(0,0),(1,0),(1,1),(0,1)])
d(); META['bush']=dict(c=[0,.1,0])
# vehicles (front faces +y) -------------------------------------------------
def car(name,L,W,belt,roof,hood,zones,sill=.30,wheel=.34,bed=False):
    g,d=obj(name); ys=np.linspace(-L/2,L/2,27); f=lambda y,t:float(np.interp(y,*zip(*t))); cab0,rf0,rf1,cab1=zones; R=[]; wb=(-L*.305,L*.315)
    top=[(-L/2,belt*.80),(-L/2+.10,belt*.965),(cab0,belt),(cab1,belt*.985),(L/2-.55,hood),(L/2-.14,hood*.93),(L/2,hood*.74)] if not bed else [(-L/2,belt*.98),(cab0,belt),(cab1,belt),(L/2-.35,hood),(L/2-.08,hood*.95),(L/2,hood*.78)]
    wid=[(-L/2,.84),(-L/2+.14,.95),(-L*.3,1),(L*.25,1),(L/2-.35,.95),(L/2-.08,.86),(L/2,.78)]; bot=[(-L/2,sill+.16),(-L/2+.25,sill),(L/2-.3,sill),(L/2,sill+.12)]
    for y in ys:
        w=W/2*f(y,wid); z=f(y,top); b=f(y,bot); R.append([(-w*.90,y,b),(-w*.985,y,b+.10),(-w,y,b+(z-b)*.45),(-w*.985,y,b+(z-b)*.74),(-w*.94,y,z-.055),(-w*.84,y,z),(-w*.4,y,z+.03),(0,y,z+.038),(w*.4,y,z+.03),(w*.84,y,z),(w*.94,y,z-.055),(w*.985,y,b+(z-b)*.74),(w,y,b+(z-b)*.45),(w*.985,y,b+.10),(w*.90,y,b)])
    g.grid('paint',R); g.poly('paint',R[-1][::-1]); g.poly('paint',R[0]); g.box('black',-W*.43,-L/2+.3,sill-.05,W*.43,L/2-.3,sill+.12,(.03,.03,.03))
    def ring(z,y0,y1,w,rr=.16): 
        o=[]
        for cx,cy,a0 in ((w-rr,y1-rr,0),(-w+rr,y1-rr,1),(-w+rr,y0+rr,2),(w-rr,y0+rr,3)):
            for t in(0,.5,1): a=(a0+t)*math.pi/2; o.append((cx+rr*math.cos(a),cy+rr*math.sin(a),z))
        return o
    bw,rw=W*.455,W*.355; zb=belt-.03; A=ring(zb,cab0,cab1,bw); B=ring(roof-.05,rf0,rf1,rw,.2); g.grid('carglass',[A,B],(.02,.025,.03),cv=True)
    B1=ring(roof,rf0+.12,rf1-.12,rw-.10,.2); Bx=ring(roof-.07,rf0-.025,rf1+.03,rw+.02,.2); g.grid('paint',[Bx,B,B1],cv=True); g.poly('paint',B1)
    mid=(rf0+rf1)/2+.02
    for s in(-1,1):
        P=lambda y0,y1,r=.035:g.tube('paint',[(s*bw,y0,zb),(s*rw,y1,roof-.045)],r,6)
        P(cab1-.12,rf1-.1,.04); P(cab0+.12,rf0+.1,.05); g.tube('black',[(s*(bw+.004),mid,zb),(s*(rw+.006),mid,roof-.05)],.035,5,(.02,.02,.02))
        if name=='car1': P(cab0+.95,rf0+.8,.045)
        g.box('black',min(s*bw,s*(bw+.02)),cab0+.15,zb-.02,max(s*bw,s*(bw+.02)),cab1-.12,zb+.02,(.03,.03,.03))
        g.push(s*(W/2+.07),cab1-.42,belt+.02); g.cbox('paint',0,0,0,.18,.12,.15); g.pop()
        for yd in (mid-.98,mid+.0): g.box('black',s*W*.499-.004,yd-.004,sill+.12,s*W*.499+.006,yd+.006,belt-.06,(.03,.03,.03)); g.box('metal',min(s*W*.497,s*W*.512),yd+.12,belt-.17,max(s*W*.497,s*W*.512),yd+.30,belt-.14,(.5,.5,.5))
        for y in wb:
            g.push(s*(W/2-.10),y,wheel); g.pushm(np.array([[0,0,s,0],[0,1,0,0],[-s,0,0,0],[0,0,0,1.]]))
            g.cyl('black',0,0,-.02,wheel+.075,.115,22,(.012,.012,.012)); g.lathe('tire',[(wheel*.62,.13),(wheel*.95,.14),(wheel,.10),(wheel,-.12)],22,(.03,.03,.032)); g.cyl('black',0,0,.0,wheel*.63,.09,18,(.05,.05,.05)); g.lathe('metal',[(wheel*.64,.135),(wheel*.56,.10)],22,(.62,.63,.65)); g.cyl('metal',0,0,.09,.065,.03,10,(.62,.63,.65))
            for k in range(5): a=k*2*math.pi/5; g.push(0,0,0,a); g.box('metal',.03,-.032,.085,wheel*.6,.032,.115,(.62,.63,.65)); g.pop()
            g.pop(); g.pop()
        hz=hood*.80; g.push(s*W*.335,L/2-.115,hz); g.box('headlight',-.19,-.1,-.065,.19,.105,.07,(1,1,1)); g.pop(); g.push(s*W*.36,-L/2+.06,belt*.80); g.box('taillight',-.17,-.055,-.07,.17,.1,.075,(1,1,1)); g.pop()
    g.box('black',-W*.24,L/2-.1,hood*.62,W*.24,L/2+.012,hood*.86,(.02,.02,.02)); g.box('black',-W*.36,L/2-.1,sill+.1,W*.36,L/2+.02,sill+.24,(.03,.03,.03)); g.box('black',-W*.38,-L/2-.02,sill+.12,W*.38,-L/2+.1,sill+.28,(.03,.03,.03))
    g.box('trim',-.15,-L/2-.03,belt*.60,.15,-L/2+.02,belt*.60+.15,(.8,.82,.86))
    if bed: g.box('black',-W*.40,-L/2+.14,belt-.05,W*.40,cab0-.1,belt+.05,(.03,.03,.03))
    d(); META[name]=dict(L=L,W=W)
car('car0',4.75,1.84,.98,1.46,.86,(-1.75,-.95,.35,1.15)); car('car1',4.65,1.90,1.12,1.74,1.04,(-2.12,-1.85,.45,1.12),.36,.37); car('car2',5.7,2.0,1.22,1.92,1.18,(-.62,-.42,.78,1.42),.44,.41,True)
# train -----------------------------------------------------------------
def coach(name,L,loco=False):
    g,d=obj(name); st=(.55,.57,.6); w=1.5; P=[(-w,.95),(-w,3.35),(-w*.93,3.75),(-w*.66,4.05),(0,4.2),(w*.66,4.05),(w*.93,3.75),(w,3.35),(w,.95)]; Y=[-L/2,L/2] if not loco else [-L/2,L/2-2.2,L/2-.9,L/2]; S=[(1,1)]*2 if not loco else [(1,1),(1,1),(.93,.90),(.72,.60)]
    R=[[(x*a,y,.95+(z-.95)*b) for x,z in P] for y,(a,b) in zip(Y,S)]; g.grid('train',R,st if not loco else (.10,.16,.24),smooth=False); g.poly('train',R[-1][::-1],(.10,.16,.24) if loco else st); g.poly('train',R[0],st); g.box('black',-1.3,-L/2+.4,.45,1.3,L/2-.4,.98,(.05,.05,.05))
    for s in(-1,1):
        e=lambda y0,z0,y1,z1,m,c,o=.012:g.poly(m,[(s*(w+o),y0,z0),(s*(w+o),y1,z0),(s*(w+o),y1,z1),(s*(w+o),y0,z1)][::s],c)
        if not loco:
            e(-L/2+1.8,2.2,L/2-1.8,3.05,'trainglass',(1,1,1)); e(-L/2,1.15,L/2,1.32,'train',(.06,.16,.33)); e(-L/2,3.2,L/2,3.3,'train',(.42,.08,.08)); [e(y,2.2,y+.18,3.05,'train',st,.02) for y in np.arange(-L/2+3.4,L/2-1.8,1.65)]
            for y in(-L/2+.45,L/2-1.35): e(y,1.0,y+.9,3.2,'train',(.42,.44,.47)); e(y+.22,2.2,y+.68,3.0,'trainglass',(1,1,1),.02)
        else:
            e(-L/2,1.7,L/2-2.3,2.0,'train',(.62,.64,.66)); e(-L/2,1.3,L/2-2.3,1.42,'train',(.42,.08,.08)); e(L/2-3.6,2.5,L/2-2.7,3.3,'trainglass',(1,1,1)); [e(y,2.3,y+1.3,3.2,'black',(.03,.03,.035)) for y in np.arange(-L/2+1.2,L/2-6,1.8)]
        for yy in (-L/2+3.4,L/2-3.4):
            g.box('black',min(s*.8,s*1.15),yy-1.7,.35,max(s*.8,s*1.15),yy+1.7,.75,(.06,.06,.06))
            for o in(-1.2,1.2): g.pushm(np.array([[0,0,s,s*.72],[0,1,0,yy+o],[-s,0,0,.46],[0,0,0,1.]])); g.cyl('metal',0,0,0,.46,.12,18,(.25,.23,.22)); g.pop()
    if loco: g.poly('trainglass',[(1.08,L/2-.86,2.75),(-1.08,L/2-.86,2.75),(-.95,L/2-.42,2.75-.0),(.95,L/2-.42,2.75)][::-1],(1,1,1)) if False else g.box('trainglass',-1.05,L/2-1.0,2.75,1.05,L/2-.62,3.35,(1,1,1)); [g.box('headlight',x-.14,L/2-.1,1.7,x+.14,L/2+.03,1.95) for x in(-.7,.7)]; g.box('headlight',-.2,L/2-.95,3.55,.2,L/2-.68,3.75); g.box('black',-1.2,L/2-.4,.35,1.2,L/2+.25,.95,(.05,.05,.05)); [g.cbox('black',0,y,4.1,1.5,1.5,.25,(.05,.05,.05)) for y in(-6,-3,0)]
    d()
coach('loco',20,True); coach('coach',25.5)
g,d=obj('caboose'); red=lin('8e2a1f'); L=9.5
g.box('siding.paint',-1.45,-L/2,1.05,1.45,L/2,3.3,red); g.box('siding.paint',-1.1,-1.3,3.3,1.1,1.3,4.35,red); g.box('trim',-1.6,-L/2-.9,3.3,1.6,L/2+.9,3.42,(.06,.06,.06)); g.box('trim',-1.25,-1.45,4.35,1.25,1.45,4.45,(.06,.06,.06)); g.box('wood',-1.45,-L/2-.9,.95,1.45,L/2+.9,1.08,(.5,.5,.5)); g.box('black',-1.2,-L/2,.6,1.2,L/2,.96,(.04,.04,.04))
for s in(-1,1):
    for y in(-3.2,-1.4,1.4,3.2): x=s*1.46; g.box('trim',min(x,x+s*.04),y-.42,1.9,max(x,x+s*.04),y+.42,2.8,(.85,.8,.65)); g.poly('glass',[(x+s*.05,y-.34,1.98),(x+s*.05,y+.34,1.98),(x+s*.05,y+.34,2.72),(x+s*.05,y-.34,2.72)][::s],(.3,.5,0))
    for yy in(-3,3):
        for o in(-.8,.8): g.pushm(np.array([[0,0,s,s*.72],[0,1,0,yy+o],[-s,0,0,.42],[0,0,0,1.]])); g.cyl('metal',0,0,0,.42,.12,16,(.2,.18,.17)); g.pop()
    for x in(-1.35,1.35): g.tube('metal',[(x,s*(L/2+.85),1.05),(x,s*(L/2+.85),2.1),(x*.3,s*(L/2+.85),2.1),(x*.3,s*(L/2+.85),1.05)],.025,5,(.8,.65,.15)); g.tube('metal',[(x,s*(L/2+.8),1.05),(x,s*(L/2+.8),3.3)],.03,5,(.8,.65,.15))
d()
# street furniture ---------------------------------------------------------
ir=(.045,.06,.055)
g,d=obj('lamp'); g.lathe('metal',[(.21,0),(.21,.14),(.15,.22),(.13,.6),(.075,.72),(.058,2.0),(.05,3.3),(.10,3.38),(.06,3.45),(.14,3.56)],10,ir); g.lathe('globe',[(.10,3.56),(.19,3.72),(.21,3.88),(.17,4.05),(.06,4.18)],12); g.lathe('metal',[(.09,4.16),(.05,4.24),(.02,4.36),(.0,4.42)],8,ir); d()
g,d=obj('bench')
for i in range(4): g.box('wood',-.85,-.22+i*.115,.43,.85,-.12+i*.115,.47,(.95,.9,.85))
for i in range(4): g.box('wood',-.85,.255+i*.02,.55+i*.105,.85,.285+i*.02,.63+i*.105,(.95,.9,.85))
for x in(-.75,.75): g.tube('metal',[(x,-.2,0),(x,-.2,.43),(x,.25,.43),(x,.36,.95)],.025,6,ir); g.tube('metal',[(x,.25,.43),(x,.3,0)],.025,6,ir); g.tube('metal',[(x,-.2,.43),(x,-.22,.64),(x,.27,.66)],.02,6,ir)
d()
g,d=obj('bin'); g.lathe('metal',[(.24,0),(.27,.05),(.29,.85),(.31,.88),(.31,.93),(.2,1.02),(.16,1.02)],14,ir); d()
g,d=obj('hydrant'); g.lathe('metal',[(.16,0),(.16,.05),(.11,.08),(.11,.5),(.14,.52),(.13,.62),(.05,.72),(.04,.78),(0,.78)],12,lin('b5231c')); g.pushm(np.array([[0,0,1,0],[0,1,0,0],[-1,0,0,.42],[0,0,0,1.]])); g.cyl('metal',0,0,-.19,.055,.38,8,lin('b5231c')); g.pop(); d()
g,d=obj('table'); g.cyl('wood',0,0,.72,.42,.035,14,(.8,.8,.8)); g.cyl('metal',0,0,0,.03,.72,6,ir); g.cyl('metal',0,0,0,.24,.03,12,ir)
for i in range(3): a=i*2.094+.4; g.push(math.cos(a)*.75,math.sin(a)*.75,0,a-math.pi/2); g.box('wood',-.2,-.2,.44,.2,.2,.47); g.box('wood',-.2,.17,.6,.2,.2,.86); [g.box('metal',x-.012,yy-.012,0,x+.012,yy+.012,.86 if yy>0 else .44,ir) for x in(-.18,.18) for yy in(-.18,.18)]; g.pop()
g.cyl('metal',0,0,.7,.02,1.75,6,(.7,.7,.7))
for i in range(8): a,b=i*math.pi/4,(i+1)*math.pi/4; g.poly('cloth',[(1.3*math.cos(a),1.3*math.sin(a),2.05),(1.3*math.cos(b),1.3*math.sin(b),2.05),(0,0,2.5)])
d()
g,d=obj('planter'); g.lathe('concrete',[(.30,0),(.42,.5),(.46,.52),(.46,.58),(.38,.58),(.36,.5),(0,.5)],14,(.85,.8,.75)); r=np.random.default_rng(2)
for i in range(16): a=r.random()*6.28; p=np.array([r.normal(0,.15),r.normal(0,.15),.72]); u=np.array([math.cos(a),math.sin(a),0])*.3; v=np.array([0,0,.28]); g.poly('leaf_oval',[p-u-v,p+u-v,p+u+v,p-u+v],(.8,.9,.8),[(0,0),(1,0),(1,1),(0,1)])
for i in range(46): a=r.random()*6.28; q=r.random()**.5*.40; p=np.array([q*math.cos(a),q*math.sin(a),.78+r.random()*.25]); c=[lin('d8416a'),lin('f3c33c'),lin('f0ece2')][i%3]; [g.poly('cloth',[p+[.045*math.cos(t),.045*math.sin(t),k] for t in(0,2.1,4.2)],c) for k in (0,)]
d(); META['planter']=dict(c=[0,.6,0])
g,d=obj('pole'); g.cyl('bark',0,0,-.5,.16,10.8,8,(.9,.8,.7),.12); g.box('wood',-1.15,-.06,9.3,1.15,.06,9.42,(.6,.6,.6)); [g.cyl('metal',x,0,9.42,.035,.14,6,(.4,.45,.42)) for x in(-1.05,-.5,.5,1.05)]; g.cyl('metal',.32,.0,7.7,.22,.9,10,(.45,.47,.47)); d()
g,d=obj('stop'); g.cbox('metal',0,0,0,.05,.05,2.3,(.35,.37,.37)); q=[(.38*math.cos(math.pi/8+i*math.pi/4),-.045,2.35+.38*math.sin(math.pi/8+i*math.pi/4)) for i in range(8)]; g.poly('trim',q,(.85,.85,.85)); g.poly('trim',[(x*.93,-.05,2.35+(z-2.35)*.93) for x,_,z in q],lin('b3131a')); g.poly('metal',[(x,.03,z) for x,_,z in q[::-1]],(.5,.5,.5)); g.text('trim','STOP',0,-.053,2.35,.27,(.9,.9,.9),bpy.data.fonts.load(__import__('os').path.abspath('tools/fonts/oswald.ttf')),.001); d()
g,d=obj('marker'); [g.cbox('metal',x,0,0,.07,.07,2.2,lin('2c5a3e')) for x in(-.55,.55)]; g.box('metal',-.62,-.045,1.05,.62,.045,2.1,lin('1f4a31')); g.box('trim',-.62,-.052,1.05,.62,-.044,1.09,gold:=lin('c9a24a')); g.box('trim',-.62,-.052,2.06,.62,-.044,2.1,gold); g.lathe('trim',[(.0,2.1),(.12,2.16),(.1,2.3),(0,2.36)],10,gold); [g.box('trim',-.5+.0,-.050,1.24+i*.09,.5-(.25 if i%3==0 else .05*(i%2)),-.044,1.27+i*.09,gold) for i in range(8)]; d()
g,d=obj('lantern'); br=lin('a87a2c'); g.lathe('metal',[(.13,0),(.13,.06),(.10,.09),(.10,.12)],12,br); g.lathe('flame',[(.085,.12),(.105,.2),(.10,.3),(.075,.36)],12); g.lathe('metal',[(.10,.35),(.11,.38),(.06,.46),(.05,.5),(0,.5)],12,br); [g.tube('metal',[(.12*math.cos(a),.12*math.sin(a),.05),(.13*math.cos(a),.13*math.sin(a),.24),(.09*math.cos(a),.09*math.sin(a),.4)],.007,4,br) for a in np.arange(4)*math.pi/2+.78]; g.tube('metal',[(-.11,0,.36),(-.12,0,.52),(0,0,.66),(.12,0,.52),(.11,0,.36)],.008,5,br); d()
g,d=obj('signal'); g.cyl('metal',0,0,0,.07,4.2,8,(.55,.57,.57)); g.cyl('metal',0,0,0,.2,.3,8,(.4,.4,.4)); [(g.pushm(np.array([[math.cos(a),0,math.sin(a),0],[0,1,0,-.09],[-math.sin(a),0,math.cos(a),3.75],[0,0,0,1.]])),g.box('trim',-.6,-.012,-.1,.6,.012,.1,(.85,.85,.85)),g.pop()) for a in(.72,-.72)]; g.box('metal',-.5,-.05,2.82,.5,.05,2.9,(.1,.1,.1)); [g.cbox('metal',x,-.03,2.62,.4,.08,.4,(.03,.03,.03)) for x in(-.42,.42)]; d()
for k,x in(('sigL',-.42),('sigR',.42)): g,d=obj(k); g.pushm(np.array([[1,0,0,x],[0,0,1,-.12],[0,-1,0,2.82],[0,0,0,1.]])); g.cyl('siglight',0,0,-.02,.13,.03,14); g.pop(); g.pushm(np.array([[1,0,0,x],[0,0,-1,-.12],[0,1,0,2.82],[0,0,0,1.]])); g.cyl('siglight',0,0,0,.13,.02,14); g.pop(); d()
g,d=obj('gate'); [g.box('trim',i*.8,-.03,-.06,(i+1)*.8,.03,.06,(.85,.85,.85) if i%2 else lin('c4161c')) for i in range(8)]; g.box('metal',-.9,-.1,-.12,0,.1,.12,(.3,.3,.3)); d()
g,d=obj('gazebo'); O=[(3.1*math.cos(math.pi/8+i*math.pi/4),3.1*math.sin(math.pi/8+i*math.pi/4)) for i in range(8)]; w=lin('e9e5d8'); g.poly('wood',[(x*1.05,y*1.05,.45) for x,y in O],(.8,.78,.75))
for i in range(8):
    p,q=O[i],O[(i+1)%8]; L=math.dist(p,q); g.cyl('trim',p[0],p[1],.45,.085,2.6,8,w); g.push(p[0],p[1],0,math.atan2(q[1]-p[1],q[0]-p[0])); g.box('trim',-.1,-.2,-.3,L+.1,.1,.45,(.6,.6,.58)); g.box('trim',0,-.05,2.75,L,.05,3.1,w)
    if i!=5: g.box('trim',0,-.03,1.25,L,.03,1.33,w); g.box('trim',0,-.02,.6,L,.02,.66,w); [g.box('trim',x,-.015,.66,x+.03,.015,1.25,w,skip='td') for x in np.arange(.15,L,.17)]
    g.pop(); a=[(x*1.2,y*1.2,3.0) for x,y in(p,q)]; g.poly('shingle',[a[0],a[1],(0,0,5.2)],(.75,.6,.55)); g.poly('trim',[a[1],a[0],(0,0,3.1)],w)
g.lathe('trim',[(.25,5.0),(.12,5.3),(.05,5.9),(0,5.95)],8,w); g.box('wood',-.8,-3.7,-.3,.8,-3.0,.2,(.8,.78,.75)) ; d()
g,d=obj('goal'); [g.tube('trim',p,.05,6,(.9,.9,.9)) for p in ([(-3.6,0,0),(-3.6,0,2.4),(3.6,0,2.4),(3.6,0,0)],[(-3.6,0,2.4),(-3.6,1.8,0),(-3.6,0,0)],[(3.6,0,2.4),(3.6,1.8,0),(3.6,0,0)])]; d()
# people: separate parts, skinned in the browser (facing +y) ------------------
def loft(g,mat,rings,seg=14,col=(1,1,1),caps=True,e=2.3):
    R=[]
    for cx,cy,z,rx,ry in rings:
        o=[]
        for j in range(seg): a=2*math.pi*j/seg; c,s=math.cos(a),math.sin(a); k=(abs(c)**e+abs(s)**e)**(-1/e); o.append((cx+rx*c*k,cy+ry*s*k,z))
        R.append(o)
    g.grid(mat,R,col,cv=True,flip=rings[0][2]>rings[-1][2])
def person(pre,fem=0):
    g,d=obj(pre+'_torso'); sh=.205-.022*fem; hip=.165+.012*fem
    loft(g,'top',[(0,0,.86,hip,.115),(0,0,.87,hip+.012,.128),(0,0,.95,hip+.006,.125),(0,.005,1.08,.158-.012*fem,.115),(0,.012,1.22,.172-.012*fem,.122+.012*fem),(0,.008,1.33,.19-.012*fem,.126+.008*fem),(0,-.004,1.40,sh+.004,.112),(0,-.008,1.452,sh-.022,.098),(0,-.012,1.49,.125,.082),(0,-.010,1.52,.082,.074),(0,-.006,1.55,.068,.068)],18); g.box('black',-.005,.118,.9,.005,.137,1.45,(.12,.12,.12)) if not fem else None; d()
    g,d=obj(pre+'_hips'); loft(g,'pants',[(0,0,.84,.10,.10),(0,0,.86,hip-.01,.112),(0,0,.99,hip-.008,.112)],16); d()
    g,d=obj(pre+'_head'); loft(g,'skin',[(0,-.01,1.46,.062,.06),(0,-.004,1.56,.055,.058),(0,.018,1.585,.052,.066),(0,.022,1.61,.064,.082),(0,.014,1.65,.073,.094),(0,.006,1.70,.077,.098),(0,-.002,1.745,.075,.096),(0,-.006,1.785,.06,.078),(0,-.008,1.81,.028,.038),(0,-.008,1.815,.002,.002)],16,e=2.1)
    g.tube('skin',[(0,.098,1.705),(0,.114,1.675),(0,.118,1.664),(0,.10,1.655)],[.007,.011,.014,.008],6,cap=True); [loft(g,'skin',[(s*.078,-.005,1.655,.006,.012),(s*.082,-.007,1.675,.009,.018),(s*.082,-.01,1.70,.009,.019),(s*.078,-.01,1.715,.004,.01)],8) for s in(-1,1)]
    for s in(-1,1): g.push(s*.031,.0925,1.697); g.lathe('eye',[(.0095,-.006),(.0115,0),(.0095,.006)],8,(.03,.025,.02)); g.pop(); g.box('hair',s*.031-.016,.094,1.717,s*.031+.016,.102,1.722)
    g.box('lip',-.021,.104,1.623,.021,.108,1.631); d()
    g,d=obj(pre+'_hair')
    if fem: loft(g,'hair',[(0,-.05,1.46,.085,.045),(0,-.045,1.55,.092,.055),(0,-.035,1.64,.094,.075),(0,-.024,1.70,.092,.088),(0,-.01,1.76,.089,.102),(0,-.01,1.80,.07,.085),(0,-.012,1.83,.03,.04),(0,-.012,1.835,.002,.002)],16,e=2.1)
    else: loft(g,'hair',[(0,-.045,1.63,.066,.058),(0,-.034,1.68,.082,.076),(0,-.020,1.735,.0835,.092),(0,-.008,1.77,.080,.098),(0,-.01,1.80,.062,.078),(0,-.012,1.825,.028,.036),(0,-.012,1.828,.002,.002)],16,e=2.1)
    d(); g,d=obj(pre+'_cap'); loft(g,'cap',[(0,-.006,1.725,.086,.108),(0,-.006,1.77,.084,.106),(0,-.01,1.81,.068,.086),(0,-.012,1.84,.03,.036),(0,-.012,1.843,.002,.002)],16,e=2.1); P=[[(x*k,.07+(.105*math.sqrt(max(0,1-(x/.078)**2)))*k*1.05,1.738-.010*k-abs(x)*.12) for x in np.linspace(-.078,.078,9)] for k in(.6,1.0)]; g.grid('cap',P); g.grid('cap',[[(a,b,c-.006) for a,b,c in q] for q in P],flip=True); d()
    for s,n in((-1,'L'),(1,'R')):
        X=sh-.012; g,d=obj(pre+'_arm'+n); loft(g,'top',[(s*(X-.05),-.006,1.468,.03,.045),(s*(X-.012),-.006,1.452,.058,.068),(s*(X+.008),-.004,1.40,.066,.074),(s*(X+.018),0,1.28,.060,.066),(s*(X+.028),.002,1.17,.053,.058),(s*(X+.034),.006,1.13,.053,.057),(s*(X+.040),.012,1.05,.050,.053),(s*(X+.046),.02,.915,.040,.044),(s*(X+.047),.021,.90,.027,.03)],12)
        hx=s*(X+.047); loft(g,'skin',[(hx,.021,.915,.02,.026),(hx,.024,.88,.018,.036),(hx,.026,.84,.016,.042),(hx-s*.004,.028,.80,.014,.036),(hx-s*.010,.026,.76,.011,.030),(hx-s*.014,.022,.735,.005,.018)],10); g.tube('skin',[(hx-s*.004,.052,.875),(hx-s*.012,.072,.84),(hx-s*.018,.072,.805)],[.012,.011,.007],6,cap=True); d()
        g,d=obj(pre+'_leg'+n); lx=s*.09; loft(g,'pants',[(lx,0,.93,.082,.102),(lx,0,.86,.086,.103),(lx,.004,.72,.078,.088),(lx,.006,.55,.063,.069),(lx,.008,.49,.060,.066),(lx,.0,.40,.060,.068),(lx,-.006,.22,.053,.058),(lx,-.006,.08,.055,.066),(lx,-.006,.07,.044,.052)],12)
        loft(g,'shoe',[(lx,.055,.0,.048,.142),(lx,.055,.022,.050,.146),(lx,.05,.045,.047,.138),(lx,.03,.075,.043,.108),(lx,.0,.10,.040,.066),(lx,-.006,.125,.036,.05)],14,e=2.4); loft(g,'sole',[(lx,.055,-.004,.050,.146),(lx,.055,.022,.052,.149)],14,(.75,.75,.73),e=2.4); d()
person('m'); person('f',1)
export('assets/kit.glb'); json.dump(META,open('data/kit.json','w')); print('kit tris',sum(len(p.vertices)-2 for o in bpy.data.objects if o.type=='MESH' for p in o.data.polygons)); print({o.name.split('|')[0]:0 for o in bpy.data.objects if o.type=='MESH'}.keys())
