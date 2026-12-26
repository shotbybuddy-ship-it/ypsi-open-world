# Street furniture and utilities: assets/clutter.glb. Run: python3 tools/clutter.py && node tools/pack.mjs clutter
# Every model starts with s_, stands on z=0 and faces north (+y here, -z in the world). Vertex colours carry paint, rust and dirt.
# Material 'signs' uses the atlas from tools/street_signs.py (its uv is stored x32 to survive packing).
import sys, json, math; sys.path.insert(0,'tools')
from geo import *
reset(); UV=json.load(open('assets/street/signs.json')); R=np.random.default_rng(12)
class K(G):
    def __init__(s,name): super().__init__(); s.name=name
    def done(s,rust=.0,dirt=.5,seed=1,amt=.10):
        # weathering: darker near the ground, blotches, rust colour creeping into metal
        r=np.random.default_rng(seed)
        for mat,b in s.m.items():
            if mat in('signs','globe','chainlink','wood'): continue
            V=np.asarray(b['v'],float); C=np.asarray(b['c'],float); n=.5+.5*np.sin(V[:,0]*9+seed)*np.sin(V[:,1]*11+1.7*seed)*np.sin(V[:,2]*6.3+.6*seed); k=(1-dirt*.55*np.exp(-np.clip(V[:,2],0,9)*4.5))*(1-amt+2*amt*r.random(len(V)))
            C=C*k[:,None]; q=np.clip(rust*(n+.9*np.exp(-np.clip(V[:,2],0,9)*5))-.25*rust,0,.85)[:,None]; C=C*(1-q)+np.array(lin('553625'))*q*(.6+.5*n[:,None]); b['c']=[tuple(c) for c in C]
        s.objects(s.name)
    def plate(s,cell,w,h,z,y=0,x=0,back=True,rot=0,thick=.004):
        # a printed plate facing +y, centred at x, bottom at z
        u0,v0,u1,v1=UV[cell]; T=lambda u,v:(u*32,1-32*v); s.push(x,y,0,rot); s.poly('signs',[(w/2,thick,z),(-w/2,thick,z),(-w/2,thick,z+h),(w/2,thick,z+h)],(1,1,1),[T(u0,v0),T(u1,v0),T(u1,v1),T(u0,v1)])
        if back: s.poly('trim',[(-w/2,-thick,z),(w/2,-thick,z),(w/2,-thick,z+h),(-w/2,-thick,z+h)],(.36,.37,.37))
        s.pop()
    def rbox(s,mat,cx,cy,z0,w,d,h,rad,col=(1,1,1),seg=3,taper=0,cap=True):
        # rounded upright box with slightly rounded top
        def ring(k,z):
            o=[]; W,D,q=w/2*k,d/2*k,rad*k
            for ax,ay,a0 in((W-q,D-q,0),(-W+q,D-q,1),(-W+q,-D+q,2),(W-q,-D+q,3)):
                for t in range(seg+1): a=(a0+t/seg)*math.pi/2; o.append((cx+ax+q*math.cos(a),cy+ay+q*math.sin(a),z))
            return o
        s.grid(mat,[ring(1-taper,z0),ring(1,z0+h-rad*.5),ring(.97,z0+h)],col,cv=True)
        if cap: s.poly(mat,ring(.97,z0+h),col)
    def xcyl(s,mat,x,y,z,r,L,axis='x',seg=10,col=(1,1,1),r2=None):
        M={'x':[[0,0,1,x],[0,1,0,y],[-1,0,0,z],[0,0,0,1.]],'y':[[1,0,0,x],[0,0,1,y],[0,-1,0,z],[0,0,0,1.]]}[axis]; s.pushm(np.array(M)); s.cyl(mat,0,0,0,r,L,seg,col,r2); s.pop()
gal,iron,blk=lin('71767a'),lin('2e302f'),(.022,.023,.024); wd=lin('6a5f54'); conc=lin('9d9a92')
def wood_pole(g,H=12.2,r0=.165,r1=.105,seg=10):
    # round pole: streaky, checked, darker creosote at the butt
    zs=[-.3,.0,.35,.9,1.8,3,4.5,6,7.5,9,10.4,H-1]; Q=np.random.default_rng(5); st=.62+.55*Q.random(seg); P=[];C=[]
    for z in zs:
        t=max(0,z)/(H-1); r=r0+(r1-r0)*t; b=.55+.45*min(1,z/2.6) if z<2.6 else 1.
        for j in range(seg): a=2*math.pi*j/seg; P.append((r*math.cos(a),r*math.sin(a),z)); C.append(tuple(np.array(wd)*b*st[j]*(.85+.3*Q.random())))
    P=np.array(P).reshape(len(zs),seg,3); C=np.array(C).reshape(len(zs),seg,3); C=np.concatenate([C,C[:,:1]],1); g.grid('trim',P,C,cv=True); g.poly('trim',list(map(tuple,P[-1])),tuple(np.array(wd)*.6)); return r0,r1
g=K('s_pole'); wood_pole(g); g.box('trim',.155,-.012,.1,.168,.012,2.6,(.30,.31,.30)); g.tube('trim',[(.15,.03,2.5),(.13,.03,6),(.115,.03,9.4)],.008,4,(.2,.13,.09)); g.box('trim',-.03,.150,1.75,.04,.160,1.88,(.55,.56,.55)); g.box('trim',-.045,.152,2.05,.045,.160,2.11,(.6,.55,.2)); g.done(dirt=.2,amt=.08)
# crossarm (wires run north-south, arm east-west), insulators, braces
def insul(g,x,y,z,s=1): g.lathe('trim',[(.018*s,z-.10),(.018*s,z),(.055*s,z+.01),(.03*s,z+.045),(.05*s,z+.06),(.025*s,z+.10),(.032*s,z+.13),(0,z+.14)],7,(.30,.31,.30),cx=x,cy=y)
g=K('s_xarm'); c=tuple(np.array(wd)*1.02); g.box('trim',-1.22,.10,10.35,1.22,.20,10.47,c)
for x in(-1.12,.42,1.12): insul(g,x,.15,10.57)
for s_ in(-1,1): g.tube('trim',[(s_*.62,.205,10.38),(0,.13,9.85)],.013,4,gal)
g.tube('trim',[(-.09,0,8.6),(-.17,0,8.6)],.02,5,gal); g.lathe('trim',[(.02,8.54),(.045,8.56),(.045,8.66),(.02,8.68)],7,(.55,.55,.52),cx=-.2,cy=0); g.done(rust=.3,dirt=0)
# transformer can, cutout, arrester and leads
g=K('s_xfmr'); c=lin('8f9594'); g.lathe('trim',[(.02,8.0),(.24,8.01),(.255,8.05),(.255,8.86),(.27,8.88),(.27,8.92),(.16,9.0),(0,9.02)],14,c,cx=0,cy=.46); [g.box('trim',-.05,.1,z,.05,.24,z+.08,gal) for z in(8.2,8.7)]; insul(g,.08,.46,9.12,1.2); g.tube('trim',[(.08,.46,9.25),(.2,.3,9.7),(.42,.17,10.4)],.007,4,blk)
for x in(-.15,0,.15): g.xcyl('trim',x,.70,8.66,.022,.06,'y',6,(.5,.48,.44)); g.tube('trim',[(x,.76,8.66),(x*1.2,.85,8.35),(-.16,.35,8.3),(-.17,.02,8.6)],.011,4,blk)
g.push(.36,.14,0,0); g.lathe('trim',[(.03,9.75),(.05,9.8),(.03,9.86),(.05,9.92),(.03,9.98),(.05,10.04),(.03,10.1)],7,(.33,.2,.15)); g.tube('trim',[(0,.05,9.75),(.02,.13,10.0),(0,.05,10.12)],.01,4,(.5,.42,.28)); g.pop(); g.done(rust=.55,dirt=0,seed=3)
# cobra-head light arm for a wood pole; and a free-standing steel one
def cobra(g,z0,z1,L,r=.03):
    c=gal; g.tube('trim',[(0,.10,z0),(0,L*.35,z0+(z1-z0)*.62),(0,L*.75,z1-.03),(0,L,z1)],r,7,c); g.tube('trim',[(0,.09,z0-.55),(0,L*.36,z0+(z1-z0)*.6)],.014,5,c)
    y=L; P=[]
    for t,w,h0,h1 in((-.05,.05,-.03,.05),(.08,.10,-.05,.08),(.25,.15,-.07,.10),(.48,.165,-.075,.095),(.66,.13,-.06,.07),(.74,.05,-.03,.03)): P.append([(-w*.8,y+t,z1+h0),(-w,y+t,z1),(-w*.6,y+t,z1+h1),(0,y+t,z1+h1*1.12),(w*.6,y+t,z1+h1),(w,y+t,z1),(w*.8,y+t,z1+h0),(0,y+t,z1+h0)])
    g.grid('trim',P,lin('9ba0a0'),cv=True); g.poly('trim',P[0],c); g.poly('trim',P[-1][::-1],c); g.lathe('globe',[(.0,z1-.125),(.07,z1-.115),(.115,z1-.085),(.125,z1-.05)],10,(.9,.88,.8),cx=0,cy=y+.40)
g=K('s_arm'); cobra(g,7.75,8.45,2.35); g.box('trim',-.05,.08,7.1,.05,.12,7.9,gal); g.done(rust=.25,dirt=0,seed=4)
g=K('s_steel'); g.lathe('trim',[(.17,0),(.17,.03),(.10,.05),(.098,.1),(.09,2.5),(.055,8.3)],10,gal); g.box('trim',-.17,-.17,0,.17,.17,.03,gal); [g.cyl('trim',x,y,.03,.016,.06,5,gal) for x in(-.13,.13) for y in(-.13,.13)]; g.box('trim',-.045,-.105,.45,.045,-.088,.62,lin('7c8080')); cobra(g,8.2,8.75,2.6,.032); g.done(rust=.32,seed=5)
# decorative post with an acorn globe (Depot Town, downtown)
g=K('s_post'); c=lin('1d2422'); g.lathe('trim',[(.20,0),(.20,.10),(.165,.14),(.155,.42),(.11,.52),(.075,.60),(.07,.66)],12,c); g.lathe('trim',[(.062,.66),(.052,2.0),(.044,3.05),(.075,3.10),(.05,3.16),(.06,3.24),(.13,3.34),(.135,3.38)],12,c)
for k in range(8): a=k*math.pi/4; g.tube('trim',[(.062*math.cos(a),.062*math.sin(a),.7),(.046*math.cos(a),.046*math.sin(a),3.0)],.008,3,c)
g.lathe('globe',[(.12,3.38),(.17,3.46),(.185,3.58),(.165,3.74),(.10,3.86),(.06,3.9)],14,(.88,.86,.78)); g.lathe('trim',[(.105,3.86),(.07,3.92),(.03,3.96),(.018,4.06),(0,4.1)],10,c); g.done(rust=.10,seed=6)
# span-wire steel strain pole
g=K('s_strain'); c=lin('666b6c'); g.box('trim',-.24,-.24,0,.24,.24,.04,c); [g.cyl('trim',x,y,.04,.022,.09,6,lin('6d6a64')) for x in(-.19,.19) for y in(-.19,.19)]; g.lathe('trim',[(.175,.04),(.17,.6),(.15,3),(.125,6),(.10,8.8),(.105,8.82),(0,8.88)],12,c); g.box('trim',-.07,-.185,.5,.07,-.16,.75,c); [g.lathe('trim',[(.125,z),(.135,z+.02),(.135,z+.08),(.125,z+.1)],12,lin('6d6f6e')) for z in(5.6,7.5)]; g.tube('trim',[(.16,.03,.4),(.15,.03,4),(.13,.03,7.4)],.022,6,(.35,.36,.35)); g.done(rust=.38,seed=8)
# vertical three-light head, top hanger at z=0 and hanging down, faces +y. Lens discs are drawn separately at z -.38 -.73 -1.08
g=K('s_head'); H_=(1,1,1)
g.tube('trim',[(0,0,.0),(0,0,-.2)],.018,6,(.35,.36,.36)); g.cbox('trim',0,0,-.10,.11,.08,.10,(.35,.36,.36))
for k,z in enumerate((-.38,-.73,-1.08)):
    g.box('trim',-.17,-.10,z-.172,.17,.08,z+.172,H_); g.box('trim',-.155,-.13,z-.15,.155,-.10,z+.15,H_)
    P=[];Q=[]
    for i in range(11): a=math.radians(-28+i*23.6); P.append((.152*math.cos(a),.08,z+.152*math.sin(a))); Q.append((.158*math.cos(a),.08+.23+.05*math.sin(a),z+.158*math.sin(a)))
    g.grid('trim',[P,Q],(.030,.030,.030)); g.grid('trim',[P,Q],(.030,.030,.030),flip=True)
g.done(dirt=0,seed=9,amt=.05)
g=K('s_lens'); g.poly('lens',[(.142*math.cos(-i*math.pi/8),0,.142*math.sin(-i*math.pi/8)) for i in range(16)],(1,1,1)); g.objects('s_lens')
# pedestrian signal and push button, clamped to a pole at the origin, faces +y
g=K('s_ped'); g.box('trim',-.19,.17,2.45,.19,.34,2.87,(.035,.035,.036)); g.box('trim',-.03,.0,2.6,.03,.18,2.66,gal); g.box('trim',-.21,.33,2.86,.21,.50,2.885,(.03,.03,.03)); [g.box('trim',min(x,x+.02*np.sign(x)),.33,2.45,max(x,x+.02*np.sign(x)),.48,2.87,(.03,.03,.03)) for x in(-.19,.19)]; g.box('trim',-.05,.14,1.02,.05,.20,1.22,lin('8a7a3a')); g.xcyl('trim',0,.2,1.12,.025,.02,'y',8,(.5,.5,.5)); g.done(dirt=0,seed=10)
# control cabinet at a signal
g=K('s_cab'); c=lin('a3a69f'); g.box('concrete',-.45,-.35,-.1,.45,.35,.14,(.8,.8,.78)); g.rbox('trim',0,0,.14,.76,.58,1.36,.03,c,2); g.box('trim',-.42,-.33,1.48,.42,.33,1.53,c); g.box('trim',-.35,.29,.22,.35,.305,1.42,tuple(np.array(c)*.93)); [g.box('trim',-.22,.305,.32+i*.045,.22,.312,.34+i*.045,tuple(np.array(c)*.55)) for i in range(6)]; g.box('trim',.24,.305,.85,.28,.34,1.0,(.25,.25,.25)); g.plate('volt',.11,.15,1.1,.307,-.15,back=False); g.plate('post3',.18,.24,.75,0,.385,back=False,rot=-math.pi/2); g.done(rust=.12,seed=11)
# green pad-mounted transformer, telephone pedestal
g=K('s_pad'); c=lin('4a5a44'); g.box('concrete',-.75,-.7,-.1,.75,.7,.08,(.8,.8,.77)); g.rbox('trim',0,-.05,.08,1.15,.95,.84,.04,c,2); g.poly('trim',[(-.6,.55,.80),(-.6,-.55,.98),(.6,-.55,.98),(.6,.55,.80)][::-1],c); g.box('trim',-.6,.42,.1,.6,.54,.80,tuple(np.array(c)*.95)); g.box('trim',-.004,.54,.12,.004,.546,.78,(.03,.04,.03)); g.box('trim',.06,.54,.4,.12,.58,.52,(.3,.3,.3)); g.plate('volt',.12,.16,.5,.543,-.3,back=False); g.done(rust=.30,seed=12)
g=K('s_ped2'); g.rbox('trim',0,0,-.1,.22,.18,1.0,.03,lin('6d7a62'),2); g.box('trim',-.115,-.095,.62,.115,.095,.66,lin('58634f')); g.done(rust=.0,seed=13)
# hydrant
g=K('s_hydrant'); c=lin('9c3a26'); g.lathe('trim',[(.17,0),(.17,.04),(.115,.055),(.11,.10),(.105,.46),(.15,.475),(.15,.52),(.125,.53),(.115,.62),(.07,.69),(.035,.72),(.035,.76),(0,.76)],14,c); [g.cyl('trim',.14*math.cos(a),.14*math.sin(a),.035,.012,.04,5,(.2,.15,.12)) for a in np.arange(8)*math.pi/4]
for s_ in(-1,1): g.xcyl('trim',s_*.09,0,.40,.052,s_*.10,'x',9,c); g.xcyl('trim',s_*.19,0,.40,.060,s_*.035,'x',8,lin('a9a594'))
g.xcyl('trim',0,.09,.34,.070,.09,'y',10,c); g.xcyl('trim',0,.18,.34,.080,.04,'y',8,lin('a9a594')); g.tube('trim',[(-.19,0,.34),(-.13,.04,.27),(-.10,.02,.30)],.006,3,(.2,.17,.15)); g.done(rust=.42,seed=14)
# collection box, news box, parking meter
g=K('s_mail'); c=lin('2b3f63'); [g.box('trim',x-.02,y-.02,0,x+.02,y+.02,.22,c) for x in(-.21,.21) for y in(-.21,.21)]; P=[]
for t in range(9): a=math.pi*t/8; P.append((.25*math.cos(a),1.02+.25*math.sin(a)))
sec=[(.25,.18)]+P+[(-.25,.18)]; g.grid('trim',[[(x,y,z) for y,z in sec] for x in(-.26,.26)],c,flip=True,smooth=False); [g.poly('trim',[(x,y,z) for y,z in(sec if x<0 else sec[::-1])],c) for x in(-.26,.26)]; g.box('trim',-.21,.205,1.09,.21,.262,1.13,tuple(np.array(c)*.6)); g.box('trim',-.20,.25,.42,.20,.262,.86,tuple(np.array(c)*1.15)); g.box('trim',-.27,-.02,.17,.27,.27,.2,tuple(np.array(c)*.7)); g.plate('pay',.01,.01,.5,.2,0,back=False) if False else None; g.done(rust=.22,seed=15)
for i in range(3):
    g=K(f's_news{i}'); c=(1,1,1); [g.box('trim',x-.02,y-.02,0,x+.02,y+.02,.35,(.3,.3,.3)) for x in(-.19,.19) for y in(-.16,.16)]; g.box('trim',-.24,-.2,.33,.24,.2,1.02,c); g.poly('trim',[(-.24,.2,1.02),(-.24,-.2,1.20),(.24,-.2,1.20),(.24,.2,1.02)][::-1],c); g.poly('trim',[(-.24,-.2,1.02),(.24,-.2,1.02),(.24,-.2,1.2),(-.24,-.2,1.2)],c)
    for x in(-.24,.24): g.poly('trim',[(x,.2,1.02),(x,-.2,1.02),(x,-.2,1.2)][::(1 if x<0 else -1)],c)
    g.box('trim',-.2,.2,.5,.2,.212,1.0,(.5,.5,.5)); g.plate(f'news{i}',.34,.40,.55,.214,0,back=False); g.box('trim',.13,.2,1.02,.21,.26,1.14,(.4,.4,.4)); g.done(rust=.25,seed=16+i)
g=K('s_meter'); g.cyl('trim',0,0,0,.030,1.12,8,gal); g.lathe('trim',[(.05,0),(.05,.02),(.032,.04)],8,gal); c=lin('4b5254'); g.lathe('trim',[(.035,1.10),(.055,1.13),(.075,1.17),(.082,1.28),(.075,1.38),(.05,1.45),(0,1.47)],12,c); g.box('trim',-.05,.06,1.30,.05,.082,1.40,(.10,.12,.11)); g.box('trim',-.018,.07,1.19,.018,.09,1.25,(.5,.5,.48)); g.done(rust=.2,seed=20)
# bike rack, benches, bins
g=K('s_rack'); n=9; g.tube('trim',[(-.38,0,-.05),(-.38,0,.62)]+[(-.38+.76*(1-math.cos(math.pi*t/n))/2,0,.62+.24*math.sin(math.pi*t/n)) for t in range(1,n)]+[(.38,0,.62),(.38,0,-.05)],.026,7,lin('3b3d3e')); [g.box('trim',x-.07,-.05,0,x+.07,.05,.012,gal) for x in(-.38,.38)]; g.done(rust=.38,seed=21)
g=K('s_bench'); w=(.72,.66,.60)
for i in range(4): g.box('wood',-.9,-.17+i*.115,.435,.9,-.072+i*.115,.47,tuple(np.array(w)*(.8+.35*R.random())))
for i in range(3): g.push(0,-.205-i*.022,.56+i*.13); g.box('wood',-.9,-.016,0,.9,.016,.105,tuple(np.array(w)*(.8+.35*R.random()))); g.pop()
for x in(-.78,0,.78): g.tube('trim',[(x,.27,.0),(x,.24,.42),(x,-.17,.42),(x,-.27,.95)],.022,5,(.05,.055,.055)); g.tube('trim',[(x,-.17,.42),(x,-.25,0)],.022,5,(.05,.055,.055)); 
for x in(-.78,.78): g.tube('trim',[(x,-.20,.62),(x,.20,.64),(x,.24,.42)],.018,5,(.05,.055,.055))
g.done(rust=.22,seed=22)
g=K('s_can'); c=lin('26302c')
for k in range(20): a=k*math.pi/10; g.push(0,0,0,a); g.box('trim',-.026,.255,.06,.026,.267,.86,c,skip='d'); g.pop()
g.cyl('trim',0,0,.05,.235,.78,12,(.035,.035,.037)); [g.lathe('trim',[(.255,z),(.275,z),(.275,z+.035),(.255,z+.035)],16,c) for z in(.05,.44,.83)]; g.lathe('trim',[(.285,.87),(.29,.91),(.24,1.0),(.13,1.06),(.13,1.04)],16,c); g.done(rust=.25,seed=23)
g=K('s_cart'); c=(1,1,1); P=lambda z,w0,y0,y1:[(-w0,y0,z),(w0,y0,z),(w0,y1,z),(-w0,y1,z)]; g.grid('trim',[P(.06,.21,-.18,.24),P(.55,.25,-.25,.29),P(.96,.285,-.30,.34)],c,cv=True,smooth=False); g.box('trim',-.30,-.33,.95,.30,.36,.985,c); g.grid('trim',[[(-.30,.36,.985),(.30,.36,.985)],[(-.29,.20,1.045),(.29,.20,1.045)],[(-.29,-.28,1.06),(.29,-.28,1.06)],[(-.30,-.34,.99),(.30,-.34,.99)]],c); [g.xcyl('trim',s_*.235,-.24,.13,.13,s_*.06,'x',12,(.03,.03,.03)) for s_ in(-1,1)]; g.tube('trim',[(-.22,-.30,.93),(-.22,-.40,1.0),(.22,-.40,1.0),(.22,-.30,.93)],.014,5,c); g.box('trim',-.14,.300,.55,.14,.318,.74,(.75,.75,.75)); g.done(dirt=.7,seed=24)
# dumpster with lids, forks pockets, rust and dents
g=K('s_dump'); c=(1,1,1); W_,Df,Db=.93,.62,.72
prof=lambda x:[(x,-Db,.16),(x,Df-.12,.16),(x,Df,1.12),(x,-Db,1.42)]
g.poly('trim',prof(-W_),c); g.poly('trim',prof(W_)[::-1],c); A,B=prof(-W_),prof(W_); g.poly('trim',[B[1],A[1],A[2],B[2]],c); g.poly('trim',[A[0],B[0],B[3],A[3]],c); g.poly('trim',[A[0],A[1],B[1],B[0]],c)
for x in np.linspace(-.7,.7,4): g.box('trim',x-.03,Df-.09,.2,x+.03,Df+.015,1.05,c)
for z in(1.09,): g.box('trim',-W_-.03,Df-.05,z,W_+.03,Df+.04,z+.06,c)
[g.box('trim',min(s_*W_,s_*(W_+.12)),-.35,.62,max(s_*W_,s_*(W_+.12)),.35,.80,tuple(np.array(c)*.9)) for s_ in(-1,1)]; g.box('trim',-W_-.02,-Db-.03,1.38,W_+.02,-Db+.05,1.45,c)
for s_,op in((-1,0),(1,.13)):
    x0,x1=min(s_*.02,s_*(W_+.02)),max(s_*.02,s_*(W_+.02)); g.poly('trim',[(x0,-Db,1.46),(x0,Df+.05,1.17+op),(x1,Df+.05,1.17+op),(x1,-Db,1.46)][::-1],(.035,.036,.038)); g.poly('trim',[(x0,-Db,1.44),(x0,Df+.05,1.15+op),(x1,Df+.05,1.15+op),(x1,-Db,1.44)],(.03,.03,.03)); g.box('trim',x0,Df+.03,1.12+op,x1,Df+.055,1.17+op,(.035,.036,.038))
[g.cyl('trim',x,y,0,.07,.16,8,(.06,.06,.06)) for x in(-.8,.8) for y in(-.6,.4)]; g.done(rust=.75,seed=25,amt=.12)
# bollards, cones, barrel
g=K('s_bollard'); g.cyl('trim',0,0,-.1,.075,1.0,12,lin('b89a3c')); g.lathe('trim',[(.075,.9),(.06,.955),(.03,.98),(0,.985)],12,lin('b89a3c')); g.done(rust=.40,seed=26,amt=.15)
g=K('s_cone'); o,w_=lin('c25a2c'),(.72,.72,.70); g.box('trim',-.18,-.18,0,.18,.18,.035,(.05,.05,.05)); g.lathe('trim',[(.135,.03),(.105,.28)],14,o); g.lathe('trim',[(.105,.28),(.082,.44)],14,w_); g.lathe('trim',[(.082,.44),(.03,.70),(.026,.71)],14,o); g.done(dirt=.7,seed=27)
g=K('s_barrel'); [g.lathe('trim',[(.29-.02*i,.10+i*.18),(.275-.02*i,.28+i*.18)],16,(o,w_)[i%2]) for i in range(5)]; g.lathe('trim',[(.35,0),(.35,.08),(.29,.10)],16,(.04,.04,.04)); g.lathe('trim',[(.195,1.0),(.1,1.03),(0,1.03)],12,o); g.done(dirt=.6,seed=28)
# bus shelter, open to the front (+y)
g=K('s_shelter'); c=lin('4a4e50')
for x in(-1.6,0,1.6): g.box('trim',x-.03,-.70,0,x+.03,-.64,2.25,c)
for x in(-1.6,1.6): g.box('trim',x-.03,.44,0,x+.03,.50,2.3,c); g.box('trim',x-.02,-.67,.12,x+.02,.47,.17,c); g.box('trim',x-.02,-.67,2.1,x+.02,.47,2.15,c); g.box('pane',x-.004,-.64,.17,x+.004,.44,2.1)
g.box('trim',-1.6,-.69,.12,1.6,-.65,.17,c); g.box('trim',-1.6,-.69,2.1,1.6,-.65,2.15,c); g.box('pane',-1.57,-.674,.17,1.57,-.666,2.1); g.grid('trim',[[(-1.75,y,z),(1.75,y,z)] for y,z in((-.85,2.22),(-.3,2.34),(.3,2.36),(.75,2.28))],lin('3a3d3e'),flip=True); g.grid('trim',[[(-1.75,y,z),(1.75,y,z)] for y,z in((-.85,2.19),(-.3,2.30),(.3,2.32),(.75,2.25))],(.3,.3,.3))
g.box('trim',-1.75,.73,2.2,1.75,.76,2.30,c); g.box('trim',-1.1,-.55,.44,1.1,-.2,.48,lin('6b6f70')); [g.box('trim',x-.02,-.5,0,x+.02,-.25,.44,c) for x in(-.95,.95)]; g.plate('post0',.42,.56,1.1,0,-1.594,rot=-math.pi/2,back=False); g.done(rust=.18,seed=29)
# flat iron: tree grate, manhole, storm drain
g=K('s_grate'); c=(.055,.045,.04)
for k in range(24):
    a=k*math.pi/12; g.push(0,0,0,a); g.box('trim',-.028,.17,0,.028,.52+.10*(k%3==0),.012,c,skip='d'); g.pop()
for r_ in(.18,.35,.52): g.lathe('trim',[(r_,.013),(r_+.03,.013)],24,c)
g.box('trim',-.66,-.66,-.02,.66,-.60,.014,c); g.box('trim',-.66,.60,-.02,.66,.66,.014,c); g.box('trim',-.66,-.6,-.02,-.60,.6,.014,c); g.box('trim',.60,-.6,-.02,.66,.6,.014,c); g.poly('trim',[(-.6,-.6,.003),(.6,-.6,.003),(.6,.6,.003),(-.6,.6,.003)],(.035,.028,.022)); g.done(rust=.16,dirt=0,seed=30)
g=K('s_man'); c=(.085,.080,.075); g.lathe('trim',[(.40,-.02),(.40,.010),(.345,.013),(.34,.004)],22,c); g.poly('trim',[(.34*math.cos(i*math.pi/11),.34*math.sin(i*math.pi/11),.007) for i in range(22)],(.075,.07,.066))
for x in np.arange(-.27,.28,.09):
    for y in np.arange(-.27,.28,.09):
        if math.hypot(x,y)<.30: g.box('trim',x-.028,y-.028,.007,x+.028,y+.028,.013,(.125,.118,.11),skip='d')
g.done(rust=.12,dirt=0,seed=31)
g=K('s_drain'); g.box('trim',-.34,-.24,-.02,.34,.24,.004,(.012,.012,.012)); [g.box('trim',x-.018,-.22,-.02,x+.018,.22,.014,(.09,.08,.075)) for x in np.arange(-.30,.31,.067)]; [g.box('trim',-.36,y-.02,-.02,.36,y+.02,.016,(.1,.09,.085)) for y in(-.24,0,.24)]; [g.box('trim',x-.02,-.24,-.02,x+.02,.24,.016,(.1,.09,.085)) for x in(-.345,.345)]; g.done(rust=.16,dirt=0,seed=32)
# fences, one 2.4 m panel running east from the origin
g=K('s_fwood'); g.box('wood',-.05,-.05,-.1,.05,.05,1.9,(.52,.50,.48))
for z in(.35,1.4): g.box('wood',0,-.045,z,2.4,-.008,z+.09,(.50,.48,.46))
x=.03; k=0
while x<2.36:
    w=.14; h=1.80+R.uniform(-.03,.03); t=.42+.28*R.random(); o=R.uniform(-.004,.006); cc=(t,t*.97,t*.94); g.poly('wood',[(x+w,o,.05),(x,o,.05),(x,o,h-.05),(x+.03,o,h),(x+w-.03,o,h),(x+w,o,h-.05)],cc); g.poly('wood',[(x,o-.018,.05),(x+w,o-.018,.05),(x+w,o-.018,h-.05),(x+w-.03,o-.018,h),(x+.03,o-.018,h),(x,o-.018,h-.05)],cc); g.poly('wood',[(x,o-.018,.05),(x,o-.018,h-.05),(x,o,h-.05),(x,o,.05)],cc); x+=w+R.uniform(.004,.014); k+=1
g.done()
for nm,h in(('s_fchain',1.22),('s_fchain2',1.83)):
    g=K(nm); g.cyl('trim',0,0,-.1,.028,h+.12,7,gal); g.lathe('trim',[(.034,h+.0),(.034,h+.03),(.0,h+.06)],7,gal); g.xcyl('trim',0,0,h-.01,.019,2.4,'x',6,gal); g.poly('chainlink',[(0,.024,.02),(2.4,.024,.02),(2.4,.024,h),(0,.024,h)],(1,1,1),[(0,0),(2.4,0),(2.4,h),(0,h)]); g.done(rust=.30,seed=34)
# planters, board, small rubbish, yard things
g=K('s_planter'); g.lathe('concrete',[(.30,0),(.33,.04),(.40,.46),(.45,.48),(.45,.55),(.39,.55),(.37,.48)],14,(.82,.80,.76)); g.poly('trim',[(.37*math.cos(i*math.pi/7),.37*math.sin(i*math.pi/7),.49) for i in range(14)],(.045,.034,.025))
for i in range(60): a=R.random()*6.28; q=.33*math.sqrt(R.random()); x,y=q*math.cos(a),q*math.sin(a); t=R.normal(0,.12,2); h=R.uniform(.12,.42); w=R.uniform(.006,.016); cc=[(.20,.16,.09),(.12,.13,.06),(.26,.20,.12)][i%3]; g.poly('cloth',[(x-w,y,.48),(x+w,y,.48),(x+t[0]*h*3,y+t[1]*h*3,.48+h)],cc)
g.done(seed=35)
for i in range(2):
    g=K(f's_board{i}')
    for s_ in(1,-1): g.pushm(np.array([[s_,0,0,0],[0,s_*.97,-s_*.26,s_*.27],[0,.26,.97,0],[0,0,0,1.]])); g.plate(f'board{i}',.60,.90,.06,back=True); g.box('trim',-.31,-.02,.0,-.28,.012,1.0,(.12,.08,.05)); g.box('trim',.28,-.02,.0,.31,.012,1.0,(.12,.08,.05)); g.pop()
    g.done(seed=36)
g=K('s_cup'); g.xcyl('trim',0,0,.038,.030,.12,'x',9,(.62,.60,.55),.040); g.xcyl('trim',.12,0,.038,.043,.012,'x',9,(.12,.08,.06)); g.done(dirt=.2)
g=K('s_soda'); g.xcyl('trim',0,0,.03,.031,.11,'x',9,(.45,.46,.48)); g.xcyl('trim',.012,0,.03,.0318,.085,'x',9,(.30,.10,.08)); g.done(dirt=.2)
g=K('s_bottle'); g.xcyl('trim',0,0,.03,.031,.15,'x',8,(.35,.42,.42)); g.xcyl('trim',.15,0,.03,.031,.04,'x',8,(.35,.42,.42),.013); g.xcyl('trim',.19,0,.03,.015,.018,'x',7,(.55,.55,.6)); g.done(dirt=.2)
def crumple(name,r_,sq,col,seed,n=7):
    g=K(name); q=np.random.default_rng(seed); P=[]
    for i in range(n): 
        a=math.pi*i/(n-1); P.append([(r_*math.sin(a)*math.cos(b)*q.uniform(.55,1.1),r_*math.sin(a)*math.sin(b)*q.uniform(.55,1.1),max(0,r_*sq*(1-math.cos(a))*q.uniform(.7,1.1))) for b in np.arange(8)*math.pi/4])
    g.grid('trim',P,col,cv=True,smooth=False,flip=True); g.grid('trim',P,col,cv=True,smooth=False); g.done(dirt=.15,seed=seed)
crumple('s_paper',.06,.55,(.60,.59,.55),41); crumple('s_bag',.16,.42,(.66,.66,.65),42,8); crumple('s_wrap',.07,.25,(.55,.42,.18),43); crumple('s_sack',.30,.9,(.028,.029,.032),44,9)
g=K('s_flat'); [g.poly('trim',[(-.10,-.14,.006),(.11,-.13,.012),(.10,.14,.005),(-.09,.13,.02)][::d],(.58,.57,.52)) for d in(1,-1)]; g.done(dirt=0,seed=45)
g=K('s_pallet'); [g.box('wood',-.6,-.5+i*.155,.10,.6,-.41+i*.155,.12,tuple(np.array((.8,.74,.66))*R.uniform(.6,1))) for i in range(7)]; [g.box('wood',x-.02,-.5,.02,x+.02,.52,.10,(.55,.5,.45)) for x in(-.57,0,.57)]; [g.box('wood',-.6,-.5+i*.46,0,.6,-.41+i*.46,.02,(.55,.5,.45)) for i in range(3)]; g.done()
g=K('s_crate'); c=(1,1,1); [g.box('trim',x-.012,-.16,0,x+.012,.16,.28,c) for x in(-.16,.16)]; [g.box('trim',-.16,y-.012,0,.16,y+.012,.28,c) for y in(-.16,.16)]; g.box('trim',-.16,-.16,0,.16,.16,.02,c); g.done(dirt=.5,seed=46)
g=K('s_carton'); c=lin('9c7b56'); g.box('trim',-.25,-.19,0,.25,.19,.32,c); g.poly('trim',[(-.25,-.19,.32),(-.25,.19,.32),(-.42,.17,.36),(-.42,-.17,.36)],c); g.poly('trim',[(.25,.19,.32),(.25,-.19,.32),(.44,-.17,.24),(.44,.17,.24)],c); g.box('trim',-.03,-.194,0,.03,.194,.322,lin('b59b77')); g.done(dirt=.5,seed=47)
g=K('s_chair'); c=(1,1,1); [g.tube('trim',[(x,y,0),(x*.9,y*.9,.40)],.018,5,c) for x in(-.24,.24) for y in(-.22,.24)]; g.box('trim',-.24,-.22,.39,.24,.24,.415,c); [g.box('trim',-.22+i*.092,-.27,.42,-.16+i*.092,-.245,.80,c) for i in range(5)]; g.box('trim',-.24,-.28,.78,.24,-.24,.84,c); [g.box('trim',min(x,x*1.18),-.24,.61,max(x,x*1.18),.22,.635,c) for x in(-.24,.24)]; g.done(dirt=.5,seed=48)
g=K('s_hoop'); c=(.06,.06,.065); g.rbox('trim',0,-.9,0,.75,1.1,.18,.06,c,2); g.tube('trim',[(0,-.75,.1),(0,-.35,3.0)],.045,7,c); g.tube('trim',[(0,-.35,2.95),(0,.12,3.2)],.025,5,c); g.box('trim',-.62,.12,2.88,.62,.15,3.66,(.62,.63,.63)); g.box('trim',-.24,.151,3.0,.24,.154,3.4,(.4,.16,.1)); g.box('trim',-.20,.155,3.04,.20,.158,3.36,(.62,.63,.63)); g.tube('trim',[(.23*math.sin(a),.40-.23*math.cos(a),3.05) for a in np.linspace(0,2*math.pi,15)],.010,4,lin('b2502a'))
for k in range(12): a=k*math.pi/6; g.tube('cloth',[(.23*math.sin(a),.40-.23*math.cos(a),3.05),(.15*math.sin(a+.3),.40-.15*math.cos(a+.3),2.85),(.12*math.sin(a),.40-.12*math.cos(a),2.65)],.004,3,(.6,.6,.58))
g.done(rust=.15,seed=49)
g=K('s_guard'); g.tube('trim',[(0,0,0),(0,-.62,2.2)],.035,6,lin('b59a3a')); g.done(dirt=.6,seed=50)
g=K('s_tele'); g.box('trim',.10,-.10,5.45,.22,.10,5.95,(.10,.10,.105)); g.tube('trim',[(.05,-.5,6.42),(.09,-.2,6.05),(.12,.1,6.0),(.09,.4,6.42)],.018,5,blk); g.lathe('trim',[(.05,6.3),(.05,6.34)],6,gal); g.done(dirt=0,seed=51)
export('assets/clutter.glb'); print('models',len({o.name.split('|')[0] for o in bpy.data.objects}),'tris',{k:sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in bpy.data.objects if o.name.split('|')[0]==k) for k in sorted({o.name.split('|')[0] for o in bpy.data.objects})})
