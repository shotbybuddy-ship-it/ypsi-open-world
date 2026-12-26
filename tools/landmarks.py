# Free-standing landmarks modelled in Blender: the 1890 Water Tower and the octagonal Signal Tower. Writes assets/landmarks.glb.
# (Freighthouse, Depot, Thompson Block, Follett House and Masonic Block are built in src/buildings.js on their real outlines.)
# Run: python3 tools/landmarks.py && node tools/pack.mjs landmarks
import sys, math, random; sys.path.insert(0,'tools')
from geo import *; from arch import *
reset(); R=random.Random(5); st=(.98,.95,.90); trim=lin('b5ac97'); dark=lin('4d463c'); shin=(2.1,1.85,1.55)
def tower(name,seg,detail):
    W=G(); r0,r1,hs=8.7,8.05,25.9; rad=lambda z:r0+(r1-r0)*max(0,z)/hs
    # shaft: slightly uneven rock-faced courses, darker and stained near the ground and under the eave
    zs=[-3,0,.7,.72]+[1.5*i for i in range(1,17)]+[hs]; P=[]; C=[]
    for z in zs:
        for j in range(seg+1):
            a=2*math.pi*(j%seg)/seg; k=.12 if z<=.7 else 0; r=rad(z)+k+(.02*math.sin(a*7+z*2.1)+.015*math.sin(a*13-z*3.7) if detail else 0); P.append((r*math.cos(a),r*math.sin(a),z))
            s=(.62+.38*min(1,max(0,z)/2.2))*(1-.20*max(0,(z-22)/4))*(.93+.07*math.sin(a*3+1)+.05*math.sin(a*9+z*.4)); C.append((st[0]*s,st[1]*s*.99,st[2]*s*.97))
    n=len(zs); W.grid('stone',np.array(P).reshape(n,seg+1,3),np.array(C).reshape(n,seg+1,3),smooth=False if not detail else True)
    # corbelled stone course and wooden eave
    W.lathe('stone',[(r1,hs-.9),(r1+.18,hs-.75),(r1+.18,hs-.45),(r1+.36,hs-.3),(r1+.36,hs)],seg,st,False); W.lathe('trim',[(r1+.36,hs),(r1+.95,hs+.12),(r1+1.0,hs+.42),(r1+.55,hs+.62)],seg,trim,False)
    if detail:
        for i in range(48): a=2*math.pi*i/48; W.push(0,0,0,a); W.box('trim',r1+.3,-.07,hs-.35,r1+.85,.07,hs+.1,trim); W.pop()
    # timber shell over the tank: bulging, wood shingled
    prof=[(8.45,hs+.55),(8.75,hs+1.4),(8.85,hs+2.6),(8.72,hs+4.0),(8.35,hs+5.6),(7.7,hs+7.2),(6.8,hs+8.8),(5.6,hs+10.3),(4.2,hs+11.6),(3.0,hs+12.5),(2.5,hs+12.9)]
    P=[]; C=[]
    for i,(r,z) in enumerate(prof):
        for j in range(seg+1): a=2*math.pi*(j%seg)/seg; P.append((r*math.cos(a),r*math.sin(a),z)); s=.86+.10*math.sin(a*5+i)+.06*math.sin(a*11-i*2); C.append(tuple(c*s for c in shin))
    W.grid('shingle',np.array(P).reshape(len(prof),seg+1,3),np.array(C).reshape(len(prof),seg+1,3))
    zt=hs+12.9
    # lantern with a walk around it
    W.lathe('trim',[(2.5,zt-.15),(3.0,zt),(3.0,zt+.14),(1.9,zt+.16)],8 if detail else 6,trim,False)
    oc=lambda q:[(q*math.cos(math.pi/8+i*math.pi/4),q*math.sin(math.pi/8+i*math.pi/4)) for i in range(8)]; O=oc(1.7)
    for i in range(8):
        p,q=O[i],O[(i+1)%8]; L=math.dist(p,q); W.push(p[0],p[1],zt+.14,math.atan2(q[1]-p[1],q[0]-p[0])); wall(W,'trim',trim,0,L,0,2.3,[(.25,L-.25,.75,1.75,.25)])
        if detail: window(W,R,(.25,L-.25,.75,1.75,.25),'trim',trim,dark,'none',trim,rev=.08,lit=.1); W.box('trim',-.06,-.06,0,.06,.06,2.3,trim)
        else: W.poly('glass',[(.25,.05,.75),(L-.25,.05,.75),(L-.25,.05,1.9),(.25,.05,1.9)],(.4,.1,0))
        W.pop()
        if detail:
            a,b=oc(2.75)[i],oc(2.75)[(i+1)%8]; W.tube('metal',[(a[0],a[1],zt+1.1),(b[0],b[1],zt+1.1)],.03,5,(.2,.2,.19)); W.tube('metal',[(a[0],a[1],zt+.65),(b[0],b[1],zt+.65)],.018,4,(.2,.2,.19)); W.tube('metal',[(a[0],a[1],zt+.1),(a[0],a[1],zt+1.15)],.03,5,(.2,.2,.19))
    Z=oc(2.15); zr=zt+2.4
    for i in range(8):
        a,b=Z[i],Z[(i+1)%8]; m=(a[0]*.42,a[1]*.42); k=(b[0]*.42,b[1]*.42); W.poly('shingle',[(a[0],a[1],zr),(b[0],b[1],zr),(k[0],k[1],zr+1.25),(m[0],m[1],zr+1.25)],shin); W.poly('shingle',[(m[0],m[1],zr+1.25),(k[0],k[1],zr+1.25),(0,0,zr+1.95)],shin); W.poly('trim',[(b[0],b[1],zr),(a[0],a[1],zr),(0,0,zr)],dark); W.poly('trim',[(a[0],a[1],zr-.18),(b[0],b[1],zr-.18),(b[0],b[1],zr+.02),(a[0],a[1],zr+.02)],trim)
    W.tube('metal',[(0,0,zr+1.8),(0,0,44.8)],[.06,.02],6,(.25,.25,.23)); W.lathe('metal',[(.02,zr+2.1),(.16,zr+2.25),(.02,zr+2.42)],8,(.4,.36,.25))
    # ring of little round-headed windows in the shell
    for i in range(12):
        a=2*math.pi*i/12+.13; W.push(0,0,0,a); W.push(9.02,0,hs+2.0,math.pi/2)
        if detail: W.box('trim',-.62,-.02,-.1,.62,.6,1.55,trim,skip='b'); window(W,R,(-.42,.42,.1,.95,.4),'trim',trim,dark,'none',trim,rev=.10,lit=.05,panes=(2,1)); gable(W,-.7,.7,-.1,1.4,1.5,.42,.08,wmat='trim',wcol=trim,trim=trim)
        W.poly('glass',[(-.4,-.03,.12),(.4,-.03,.12),(.4,-.03,1.25),(-.4,-.03,1.25)],(.3,.05,0)); W.pop(); W.pop()
    # slit windows that climb with the inner stair, and the arched west door
    for i in range(9):
        a=.6+i*.83; z=3.4+i*2.35; W.push(0,0,0,a); W.push(rad(z)+.03,0,z,math.pi/2)
        W.box('stone',-.62,-.10,-.28,.62,.05,0,(.8,.78,.72),skip='b'); W.poly('glass',[(-.34,-.02,0),(.34,-.02,0),(.34,-.02,1.7),(-.34,-.02,1.7)],(.2+i*.07,.05,0))
        if detail:
            for x in(-.44,.34): W.box('stone',x,-.09,0,x+.1,.05,1.7,(.85,.83,.77),skip='b')
            W.box('trim',-.34,-.05,.82,.34,-.02,.88,dark); W.box('trim',-.02,-.045,0,.02,-.02,1.7,dark)
        W.box('stone',-.6,-.14,1.7,.6,.05,2.05,(.84,.82,.76),skip='b'); W.pop(); W.pop()
    W.push(0,0,0,math.pi); W.push(rad(1)+.1,0,0,math.pi/2); A=arcpts(-1.0,1.0,2.3,.98,10); O2=arcpts(-1.55,1.55,2.3,1.5,10)
    W.poly('door',[(-1,-.06,.35),(1,-.06,.35)]+[(x,-.06,z) for x,z in A[::-1]],lin('3b3027'))
    for (a,b),(c,d),(e,f),(g,h) in zip(A,A[1:],O2,O2[1:]): W.poly('stone',[(a,-.28,b),(c,-.28,d),(g,-.28,h),(e,-.28,f)],(.9,.88,.82)); W.poly('stone',[(e,-.28,f),(g,-.28,h),(g,.2,h),(e,.2,f)],(.8,.78,.72)); W.poly('stone',[(c,-.28,d),(a,-.28,b),(a,-.05,b),(c,-.05,d)],(.5,.48,.44))
    for x in(-1.55,1.0): W.box('stone',x,-.28,0,x+.55,.2,2.3,(.88,.86,.8),skip='b')
    if detail:
        for x in(-.5,0,.5): W.box('trim',x-.015,-.075,.35,x+.015,-.06,2.9,dark)
        for z in(.9,1.9): W.box('metal',-.95,-.09,z,-.1,-.06,z+.07,(.1,.1,.1)); W.box('metal',.1,-.09,z,.95,-.06,z+.07,(.1,.1,.1))
        W.box('stone',-.08,-.16,4.3,.08,.05,5.3,(1,.98,.92),skip='b'); W.box('stone',-.36,-.16,4.72,.36,.05,4.9,(1,.98,.92),skip='b') # cross left by the stonemasons
        for i in range(3): W.box('concrete',-1.7-.3*(2-i)*0,-.35*(i+1)-.2,-1,1.7,-.35*i-.2,.35-.115*i,(.8,.79,.76),skip='b')
        W.box('metal',2.3,-.35,-.2,3.2,.1,1.3,(.42,.45,.41),skip='b'); W.tube('metal',[(3.6,-.15,-.3),(3.6,-.15,6)],.04,6,(.4,.4,.39))
    W.pop(); W.pop(); W.objects(name)
tower('watertower',64,1); tower('watertowerL',24,0)
def signal(name,det):
    E=G(); wc=lin('8f957f'); tc=lin('b9b3a0'); octa=lambda q:[(q*math.cos(math.pi/8+i*math.pi/4),q*math.sin(math.pi/8+i*math.pi/4)) for i in range(8)]
    def ring(rad,f):
        O=octa(rad)
        for i in range(8): p,q=O[i],O[(i+1)%8]; L=math.dist(p,q); E.push(p[0],p[1],0,math.atan2(q[1]-p[1],q[0]-p[0])); f(i,L); E.pop()
    def base(i,L):
        E.box('block',-.03,-.04,-1.2,L+.03,.1,.35,(.8,.78,.73),skip='b'); o=[(L/2-.3,L/2+.3,2.9,4.0,0)] if i%2 and det else []; wall(E,'siding',wc,0,L,.35,5.3,o)
        for q in o: window(E,R,q,'siding',wc,tc,'flat',tc,rev=.07,lit=.1,panes=(2,2))
        E.box('trim',-.06,-.05,.35,.06,.05,5.3,tc)
        if i==5: E.box('door',L/2-.42,-.05,.35,L/2+.42,.0,2.35,lin('3f3a30')); E.box('trim',L/2-.52,-.06,2.35,L/2+.52,.0,2.47,tc)
    ring(1.72,base)
    def top(i,L):
        E.box('trim',-.04,-.10,5.15,L+.04,.4,5.42,tc); o=[(.14,L-.14,6.25,7.75,0)]; wall(E,'siding',wc,0,L,5.42,8.2,o if det else []); 
        if det: window(E,R,o[0],'siding',wc,tc,'none',tc,rev=.07,lit=.15,panes=(3,2))
        else: E.poly('glass',[(.14,-.03,6.25),(L-.14,-.03,6.25),(L-.14,-.03,7.75),(.14,-.03,7.75)],(.4,.1,0))
        if det:
            for x in(.05,L-.05): E.poly('trim',[(x,-.09,5.2),(x,.35,4.55),(x,.35,5.2)],tc); E.poly('trim',[(x,.35,5.2),(x,.35,4.55),(x,-.09,5.2)],tc)
    ring(2.12,top); Z=octa(2.9)
    for i in range(8): a,b=Z[i],Z[(i+1)%8]; E.poly('shingle',[(a[0],a[1],8.1),(b[0],b[1],8.1),(0,0,10.3)],(.62,.62,.58)); E.poly('trim',[(b[0],b[1],8.08),(a[0],a[1],8.08),(0,0,8.2)],mul(tc,.6)); E.poly('trim',[(a[0],a[1],7.95),(b[0],b[1],7.95),(b[0],b[1],8.12),(a[0],a[1],8.12)],tc)
    E.cyl('metal',0,0,10.2,.05,1.3,6,(.25,.25,.24)); E.cyl('brick',.7,.7,8.8,.2,1.7,6,(.8,.7,.66)) if det else 0; E.objects(name)
mul=lambda c,k:tuple(x*k for x in c)
signal('signaltower',1); signal('signaltowerL',0)
export('assets/landmarks.glb'); print('tris',{o.name:sum(len(p.vertices)-2 for p in o.data.polygons) for o in bpy.data.objects if o.type=='MESH'})
