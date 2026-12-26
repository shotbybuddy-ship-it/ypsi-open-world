# Cuts the whole city floor into exact, non-overlapping pieces (road, curb, sidewalk, driveway, lot, ballast, track, lawn ...)
# and writes data/ground.bin (gzip, meshes by 128 m tile), data/surface.png (class + lift at 0.5 m), data/ginfo.png (edge distances, leaves at 1 m), data/ground.json.
# Usage: python3 tools/ground_bake.py     Reads data/world.json, data/ground.png, data/height.png.  src/ground.js draws the result.
import json,math,struct,gzip,time,collections,os
import numpy as np,cv2,shapely
from shapely import STRtree,Polygon,LineString,Point,MultiPolygon,box,prepare
from shapely.ops import unary_union
from scipy.spatial import cKDTree
T0=time.time(); log=lambda *a:print(f'{time.time()-T0:6.1f}s',*a,flush=True)
D=json.load(open('data/world.json')); X0,Z0,X1,Z1=D['bounds']; MG=170; BX=box(X0-MG,Z0-MG,X1+MG,Z1+MG)
G0=cv2.imread('data/ground.png',0); HP=cv2.imread('data/height.png',cv2.IMREAD_UNCHANGED)[...,:3]; HH=(HP[...,2].astype(np.float64)*256+HP[...,1])/65535*48-12; HN,HW=HH.shape
def height(x,z):
    u=np.clip((np.asarray(x,float)-X0)/2-.5,0,HW-1.001); v=np.clip((np.asarray(z,float)-Z0)/2-.5,0,HN-1.001); i=u.astype(int); j=v.astype(int); f=u-i; g=v-j
    return (HH[j,i]*(1-f)+HH[j,i+1]*f)*(1-g)+(HH[j+1,i]*(1-f)+HH[j+1,i+1]*f)*g
def hsh(x,z=0): s=math.sin(x*127.1+z*311.7)*43758.5453; return s-math.floor(s)
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def polys(g):
    if g is None or g.is_empty: return []
    if g.geom_type=='Polygon': return [g] if g.area>.02 else []
    return [q for p in getattr(g,'geoms',[]) for q in polys(p)]
def split(g): # break big shapes along the 8 m cell lines so later cuts stay fast
    out=[]; st=polys(g)
    while st:
        p=st.pop(); a,b,c,d=p.bounds
        if shapely.get_num_coordinates(p)<250 or max(c-a,d-b)<20: out.append(p); continue
        if c-a>d-b: m=round(((a+c)/2-1)/8)*8+1; A,B=box(a-1,b-1,m,d+1),box(m,b-1,c+1,d+1)
        else: m=round(((b+d)/2-1)/8)*8+1; A,B=box(a-1,b-1,c+1,m),box(a-1,m,c+1,d+1)
        st+=polys(p.intersection(A))+polys(p.intersection(B))
    return out
# ---------- corrections from the real sidewalk and crosswalk survey ----------
fix=dict(roads=[],bridges=[])
for i,r in enumerate(D['roads']):
    if r['n']=='Cross St E' and abs(r['p'][0][0]+175.46)<.1: r['w']=11.7; fix['roads'].append([i,11.7])
# decks reach solid ground at both ends (metres added before a and after b), at road level; Michigan Ave stays level over the high west bank first
EXT=dict(Michigan=(8,4,21),Cross=(8,8.5,0),Forest=(4,4,0),Norfolk=(-2,4,0))
for i,b in enumerate(D['bridges']):
    e0,e1,mid=EXT[b['n']]; b.update(dict(Michigan=dict(w=24.4),Cross=dict(w=17.1,road=11.7)).get(b['n'],{})); A,B_=np.array(b['a']),np.array(b['b']); d=(B_-A)/np.hypot(*(B_-A)); n_=np.array([-d[1],d[0]]); a,c=A-d*e0,B_+d*e1; lv=lambda p:float(np.mean([height(*(p+n_*o)) for o in(-b['w']*.3,0,b['w']*.3)]))+(.10 if b['k']=='rail' else .02)
    b.update(a=[round(float(q),2) for q in a],b=[round(float(q),2) for q in c],ya=round(lv(a),3),yb=round(lv(c),3)); b['mid']=[round(float(q),2) for q in a+d*mid]+[b['ya']] if mid else None; fix['bridges'].append([i,{k:b[k] for k in('a','b','ya','yb','w','road','mid')}])
def deck_y(b,x,z):
    P_=[(b['a'],b['ya'])]+([(b['mid'][:2],b['mid'][2])] if b['mid'] else [])+[(b['b'],b['yb'])]; r=None
    for (p,y0),(q,y1) in zip(P_,P_[1:]): L=math.dist(p,q); t=((x-p[0])*(q[0]-p[0])+(z-p[1])*(q[1]-p[1]))/L/L; v=y0+(y1-y0)*np.clip(t,0,1); r=v if r is None else np.where(t>0,v,r)
    return r
ROADS=D['roads']; prio=sorted(range(len(ROADS)),key=lambda i:((ROADS[i]['nfc'] or 9),-ROADS[i]['w'],i))
bld=[Polygon(b['p']).buffer(0) for b in D['buildings']]; btree=STRtree(bld)
resi=lambda b:b['t'] in(81,82,83) and b['nr']==0
campus=lambda b:b['t'] in(92,93,94,95,11,13,14) and b['c'][0]<-560
# ---------- roads ----------
def seg_at(p,s):
    for a,b in zip(p,p[1:]):
        L=math.dist(a,b)
        if s<=L: return a[0]+(b[0]-a[0])*s/L,a[1]+(b[1]-a[1])*s/L,(b[0]-a[0])/L,(b[1]-a[1])/L
        s-=L
    L=math.dist(p[-2],p[-1]); return p[-1][0],p[-1][1],(p[-1][0]-p[-2][0])/L,(p[-1][1]-p[-2][1])/L
strips=[]; own=[]
for i in prio:
    r=ROADS[i]; s=LineString(r['p']).buffer(r['w']/2,cap_style='flat',join_style='round').intersection(BX); strips.append(s); own.append(i)
# storefront streets get wider paved bays for parking between the corners: side -1 = north, t measured from the map centre line
bays=[]; stalls=[]; marks=[] # marks: (polygon, kind)  0 white 1 yellow 2 plate 3 field white
def zc(name,x):
    for r in ROADS:
        if r['n'] and r['n'].startswith(name):
            for a,c in zip(r['p'],r['p'][1:]):
                if min(a[0],c[0])<=x<=max(a[0],c[0]): return a[1]+(c[1]-a[1])*(x-a[0])/(c[0]-a[0])
def bay(name,x0,x1,side,t0,t1,fl=2.2):
    xs=[x0,x0+fl]+list(np.arange(x0+fl+8,x1-fl-4,8))+[x1-fl,x1]; z=lambda x,t:zc(name,x)+side*t
    bays.append(Polygon([(x,z(x,t0-.6)) for x in xs]+[(x,z(x,t1 if x0<x<x1 else t0)) for x in reversed(xs)]).buffer(0))
def line(a,b,w,kind=0): marks.append((LineString([a,b]).buffer(w/2,cap_style='flat'),kind))
yaw=lambda dx,dz:math.atan2(-dx,-dz)
def parallel(name,x0,x1,side,t0,t1,L=6.7):
    n=int((x1-x0)/L); z=lambda x,t:zc(name,x)+side*t; o=(x1-x0-n*L)/2
    for k in range(n+1):
        x=x0+o+k*L; line((x,z(x,t1-.1)),(x,z(x,t0)),.10)
        if k<n: xc=x+L/2; stalls.append([xc,z(xc,(t0+t1)/2+.05),yaw(-1 if side<0 else 1,0),'street'])
def angled(name,x0,x1,side,t0,t1,ang=60,pitch=3.05):
    sh=(t1-t0)/math.tan(math.radians(ang)); d=1 if side>0 else -1; z=lambda x,t:zc(name,x)+side*t; n=int((x1-x0-sh)/pitch); st=x0+(x1-x0-sh-n*pitch)/2
    for k in range(n+1):
        x=st+k*pitch; a,b=(x,x+sh) if d>0 else (x+sh,x); line((a,z(a,t0)),(b,z(b,t1-.12)),.10)
        if k<n: xc=x+pitch/2+sh/2; dx,dz=d*math.cos(math.radians(ang)),side*math.sin(math.radians(ang)); stalls.append([xc,z(xc,(t0+t1)/2+.1),yaw(dx,dz),'angle'])
for a,b in((-43,-5),(7.5,37),(43,73)): bay('Cross St E',a,b,-1,6.1,7.6); parallel('Cross St E',a+2.4,b-2.4,-1,5.1,7.6)
for a,b in((-43,-3.5),(8,36.5),(60,74)): bay('Cross St E',a,b,1,6.1,9.2); angled('Cross St E',a+2.2,b-2.2,1,3.9,9.2)
for a,b in((-487,-395),(-366,-274),(-245,-196)):
    for s in(-1,1): bay('Michigan',a,b,s,8.75,11.1); parallel('Michigan',a+2.5,b-2.5,s,8.8,11.1)
road0=unary_union(strips+bays); road=road0.buffer(4.2,join_style='round').buffer(-4.2,join_style='round').intersection(BX).union(road0)
holes=[Polygon(h) for p in polys(road) for h in p.interiors]; road=unary_union([road]+[h for h in holes if h.area<60])
deckU=unary_union([LineString([b['a'],b['b']]).buffer(b['w']/2,cap_style='flat') for b in D['bridges']]); log('road union',round(road.area))
# curbless service drives (campus, alleys) keep soft edges
soft=unary_union([s for s,i in zip(strips,own) if not ROADS[i]['nfc']]); hard=unary_union([s for s,i in zip(strips,own) if ROADS[i]['nfc']]+bays)
# ---------- residential driveways and front walks ----------
rtree=STRtree(strips); named=[i for i in range(len(ROADS)) if ROADS[i]['nfc'] and ROADS[i]['n']]; nl=[LineString(ROADS[i]['p']) for i in named]; ntree=STRtree(nl)
drives=[]; fronts=[]; doors={}; mouths=[]; dgeo=[]; dmeta=[]
river=Polygon(D['west']+D['east'][::-1]).buffer(0); rail=unary_union([LineString(p) for p in D['rail']])
for bi,b in enumerate(D['buildings']):
    if not resi(b) or bld[bi].area>420 or not BX.contains(bld[bi]): continue
    c=Point(b['c']); js=ntree.query(c.buffer(60))
    if not len(js): continue
    j=min(js,key=lambda j:nl[j].distance(c)); r=ROADS[named[j]]; q=nl[j].interpolate(nl[j].project(c)); dist=q.distance(c)
    if dist>48 or dist<r['w']/2+4: continue
    s=nl[j].project(c); _,_,tx,tz=seg_at(r['p'],s); nx,nz=(c.x-q.x)/dist,(c.y-q.y)/dist
    if abs(nx*tx+nz*tz)>.35: continue
    P=np.array(b['p'])-[q.x,q.y]; U=P@[tx,tz]; V=P@[nx,nz]; f=lambda u,v:(q.x+tx*u+nx*v,q.y+tz*u+nz*v); h=hsh(b['c'][0],b['c'][1]); hw=r['w']/2
    if V.min()<hw+2: continue
    # front walk to the middle of the street side
    iu=[(U[k],U[(k+1)%len(U)],V[k],V[(k+1)%len(V)]) for k in range(len(U))]; fr=[e for e in iu if abs(e[2]-e[3])<1.5 and max(e[2],e[3])<V.min()+2.2 and abs(e[0]-e[1])>2]
    e=max(fr,key=lambda e:abs(e[0]-e[1])) if fr else None
    if e:
        du=(e[0]+e[1])/2+(h-.5)*abs(e[0]-e[1])*.35; dv=(e[2]+e[3])/2; doors[bi]=[round(float(a),2) for a in f(du,dv)]; w=Polygon([f(du-.55,hw+.1),f(du+.55,hw+.1),f(du+.55,dv+.2),f(du-.55,dv+.2)])
        o=[k for k in btree.query(w) if k!=bi and bld[k].intersects(w)]
        if not o and hsh(bi,3)<.9: fronts.append((w,f(du,hw),(tx,tz)))
    if h<.14: continue
    for sd in((1,-1) if hsh(bi)<.5 else (-1,1)):
        u=(U.max() if sd>0 else U.min())+sd*1.75; w2=1.3+hsh(bi,7)*.35; v1=V.min()+(V.max()-V.min())*(.45+.8*hsh(bi,9)); d=Polygon([f(u-w2,hw),f(u+w2,hw),f(u+w2,v1),f(u-w2,v1)])
        if any(bld[k].distance(d)<.15 for k in btree.query(d.buffer(.3))): continue
        if d.intersects(river.buffer(8)) or d.distance(rail)<5 or any(g.distance(d)<.6 for g in dgeo[-40:]): continue
        if len(rtree.query(d,predicate='intersects'))>1: continue
        k=hsh(bi,11); kind=0 if k<.4 else 1 if k<.75 else 2 # concrete, asphalt, gravel
        ap=Polygon([f(u-w2-.8,hw),f(u+w2+.8,hw),f(u+w2,hw+1.6),f(u-w2,hw+1.6)]); d=d.union(ap); dgeo.append(d); dmeta.append((kind,(q.x,q.y,tx,tz),bi)); mouths+=[f(u+a,hw) for a in np.arange(-w2,w2+.1,.8)]
        x,z=f(u,V.min()+1.5); drives.append([round(float(x),2),round(float(z),2),round(yaw(nx,nz),3),round(float(v1-hw),1),kind]); break
log('driveways',len(drives),'front walks',len(fronts))
# ---------- sidewalks as separate strips, so slabs line up with each walk ----------
parks=unary_union([Polygon(p['p']).buffer(0) for p in D['parks']]); townB=[bld[i] for i,b in enumerate(D['buildings']) if not resi(b)]
trk=[w for w in D['walks'] if len(w['p'])>30 and math.dist(w['p'][0],w['p'][-1])<.1 and abs(w['p'][0][0]+138.84)<.1][0]['p']; loop=LineString(trk); tridge=[]
W=[];PA=[]
for w in D['walks']:
    if w['t']!='sidewalk' or w['p'] is trk: continue
    l=LineString(w['p'])
    if l.length<.3 or not l.intersects(BX): continue
    if l.intersects(river) and l.intersection(deckU).length<l.length*.4: tridge.append(w['p']) # footbridge lines, drawn as a bridge
    width=min(2.6,max(1.45,(w['w'] or 1.9)*.88)); cx=l.centroid; (PA if parks.contains(cx) and l.distance(road)>1.5 else W).append((l,width))
log('walk lines',len(W),'park paths',len(PA),'over water',tridge)
# storefront paving: everything between the curb and commercial fronts close to it
near=unary_union([p.buffer(4.6,join_style='mitre') for p,s in((p,p.distance(hard)) for p in townB) if s<7.5]); fill=near.intersection(hard.buffer(8.2,cap_style='flat',join_style='mitre')); fill=fill.buffer(-1.2).buffer(1.2).buffer(1.5).buffer(-1.5)
resU=unary_union([bld[i].buffer(3) for i,b in enumerate(D['buildings']) if resi(b)]); fill=fill.difference(resU).difference(parks); log('town fill',round(fill.area))
# ---------- parking lots: squared-off yards around commercial buildings ----------
m=(G0==4).astype(np.uint8); m=cv2.morphologyEx(m|(cv2.dilate(m,np.ones((5,5),np.uint8))&(G0==3).astype(np.uint8)),cv2.MORPH_CLOSE,np.ones((5,5),np.uint8)); cs,hi=cv2.findContours(m,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE)
lotR=unary_union([Polygon([(p[0][0]+X0+.5,p[0][1]+Z0+.5) for p in c]).buffer(0) for c,h in zip(cs,hi[0]) if len(c)>12 and h[3]<0]).buffer(1); rects=[];ents=[]
for i,b in enumerate(D['buildings']):
    if resi(b) or campus(b) or b['t'] in(61,63): continue
    rects.append(bld[i].minimum_rotated_rectangle.buffer(19 if bld[i].area>150 else 11,join_style='mitre',mitre_limit=3))
lot=unary_union(rects).intersection(lotR.buffer(5)).difference(unary_union([bld[i].buffer(6,join_style='mitre') for i,b in enumerate(D['buildings']) if resi(b)])).difference(parks).difference(river.buffer(9)).difference(rail.buffer(6))
lot=lot.buffer(-2.2,join_style='mitre').buffer(2.2,join_style='mitre').simplify(.8); lot=unary_union([p for p in polys(lot) if p.area>60])
# grass verge between lots and the street except downtown, with real entrances
verge=hard.buffer(5.4).difference(fill.buffer(3))
for p in polys(lot):
    j=min(ntree.query(p.buffer(25)),key=lambda j:nl[j].distance(p.centroid),default=None)
    if j is None: continue
    s0=nl[j].project(p.centroid)
    for ds in((0,) if p.area<900 else (-17,19)):
        x,z,tx,tz=seg_at(ROADS[named[j]]['p'],max(4,min(nl[j].length-4,s0+ds))); sd=1 if (p.centroid.x-x)*-tz+(p.centroid.y-z)*tx>0 else -1; hw=ROADS[named[j]]['w']/2
        e=Polygon([(x+tx*a-tz*sd*b,z+tz*a+tx*sd*b) for a,b in((-4.4,hw),(4.4,hw),(3.4,hw+1.7),(3.4,hw+12),(-3.4,hw+12),(-3.4,hw+1.7))])
        if e.distance(p)<1 and not any(bld[k].intersects(e) for k in btree.query(e)) and e.distance(river)>8: ents.append(e); mouths+=[(x+tx*a-tz*sd*hw,z+tz*a+tx*sd*hw) for a in np.arange(-3.6,3.7,.9)]
lot=lot.difference(verge).union(unary_union(ents)); lot=lot.buffer(-.7).buffer(.7); log('lots',round(lot.area),'entrances',len(ents))
# ---------- ramps: wherever a walk or crosswalk meets the curb ----------
ramps=[];plates=[]; roadE=road.boundary; prepare(road)
for w in D['walks']:
    l=LineString(w['p'])
    if not l.intersects(BX) or l.distance(roadE)>1.6: continue
    pts=[Point(p) for p in shapely.get_coordinates(l.intersection(roadE))]
    if w['t']!='sidewalk': pts+=[Point(w['p'][0]),Point(w['p'][-1])]
    for p in pts:
        s=roadE.project(p); q=roadE.interpolate(s)
        if q.distance(p)>1.7 or q.distance(deckU)<1: continue
        if ramps and min(math.dist((q.x,q.y),e) for e in ramps)<1.3: continue
        ramps.append((q.x,q.y))
        if w['t']=='crosswalk_painted' or hsh(q.x,q.y)<.35:
            a,b=roadE.interpolate(s-.25),roadE.interpolate(s+.25); L=a.distance(b) or 1; tx,tz=(b.x-a.x)/L,(b.y-a.y)/L; nx,nz=-tz,tx
            if road.contains(Point(q.x+nx*.4,q.y+nz*.4)): nx,nz=-nx,-nz
            plates.append(Polygon([(q.x+tx*u+nx*v,q.y+tz*u+nz*v) for u,v in((-.61,.22),(.61,.22),(.61,.83),(-.61,.83))]))
log('ramps',len(ramps),'plates',len(plates)); RK=cKDTree(np.array(ramps)); MK=cKDTree(np.array(mouths))
def ramp(x,z):
    p=np.c_[x,z]; a=RK.query(p,distance_upper_bound=2.3)[0]; b=MK.query(p,distance_upper_bound=1.6)[0]; return np.maximum(1-ss(.75,2.1,np.minimum(a,9)),1-ss(.45,1.35,np.minimum(b,9)))
def densify(g): # extra points near ramps so the curb can dip smoothly
    def ring(R):
        c=np.array(R.coords); o=[]
        for a,b in zip(c,c[1:]):
            n=max(1,int(math.dist(a,b)/.6)); q=a+(b-a)*(np.arange(n)/n)[:,None]
            if n>1: k=(RK.query(q,distance_upper_bound=2.7)[0]<9)|(MK.query(q,distance_upper_bound=1.9)[0]<9); k[0]=True; q=q[k]
            o+=q.tolist()
        return o
    return MultiPolygon([Polygon(ring(p.exterior),[ring(h) for h in p.interiors]) for p in polys(g)])
roadD=densify(road.difference(deckU)); curb=hard.buffer(4.2).buffer(-4.2).union(hard).buffer(.17,join_style='mitre').difference(road).difference(deckU)
curb=curb.difference(rail.buffer(1.9,cap_style='flat')).difference(soft.buffer(.3)).difference(river); curb=unary_union([p for p in polys(curb) if p.area>.05]); curbD=densify(curb).buffer(0); log('curb',round(curb.area/.17),'m')
# ---------- the ordered partition ----------
# piece = (polygon, material 0 grass family 1 asphalt 2 concrete 3 gravel, kind, paser, seed, frame polyline for s,t or None, class)
P=[]; C_YARD,C_ROAD,C_WALK,C_LOT,C_PARK,C_WATER,C_BALLAST,C_PATH,C_BANK=0,1,2,4,5,6,7,8,9
ends=collections.defaultdict(list)
for i,r in enumerate(ROADS):
    for e in(0,-1): ends[(round(r['p'][e][0]),round(r['p'][e][1]))].append((i,e))
zones=collections.defaultdict(list); stops=[]; sig=[tuple(s) for s in D['signals']]
cw=[LineString(w['p']) for w in D['walks'] if w['t']!='sidewalk' and LineString(w['p']).length>2.5]; cwt=STRtree(cw)
def dirn(r,e): a,b=(r['p'][0],r['p'][1]) if e==0 else (r['p'][-1],r['p'][-2]); q=math.dist(a,b) or 1; return (b[0]-a[0])/q,(b[1]-a[1])/q
for k,L in ends.items():
    if len(L)<2: continue
    R=[(i,e,ROADS[i]) for i,e in L]; n=R[0][2]['p'][R[0][1]]; signal=any(math.dist(n,s)<18 for s in sig); dirs=[dirn(r,e) for _,e,r in R]
    if len(L)==2 and (R[0][2]['n']==R[1][2]['n'] or dirs[0][0]*dirs[1][0]+dirs[0][1]*dirs[1][1]<-.6): continue
    best=min((r['nfc'] or 9) for _,_,r in R); wmax=max(r['w'] for _,_,r in R if (r['nfc'] or 9)==best); cr=lambda d,f:abs(d[0]*f[1]-d[1]*f[0])
    for (i,e,r),d in zip(R,dirs):
        o=max([q['w']/2 for (j,_,q),f in zip(R,dirs) if cr(d,f)>.4],default=0)
        if not o or not r['nfc']: continue
        zones[i].append(Point(n).buffer(o+3.4)); through=r['nfc']==best and r['w']>=wmax-.1 and sum(cr(d,f)<.35 and q['nfc']==r['nfc'] for (_,_,q),f in zip(R,dirs))>=2
        if not signal and through: continue
        lim=LineString(r['p']).length-6; s=o+1.4
        for t in np.arange(o+.2,min(o+13,lim),.3):
            c=Point(n[0]+d[0]*t,n[1]+d[1]*t)
            if any(cw[q].distance(c)<1.9 for q in cwt.query(c.buffer(2.5))): s=t+1.2
        if s>lim: continue
        x,z,tx,tz=n[0]+d[0]*s,n[1]+d[1]*s,-d[0],-d[1]; rx,rz=-tz,tx; hw=r['w']/2 # driving toward the node, the right side is (rx,rz)
        stops.append([round(float(x+rx*(hw+.9)),2),round(float(z+rz*(hw+.9)),2),round(yaw(tx,tz),3),1 if signal else 0,r['n']]); zones[i].append(LineString([n,(n[0]+d[0]*(s+.3),n[1]+d[1]*(s+.3))]).buffer(hw+1.2,cap_style='flat'))
        if signal or r['nfc']<7 or hsh(x,z)<.45: line((x+rx*.35,z+rz*.35),(x+rx*(hw-.6),z+rz*(hw-.6)),.5)
log('stops',len(stops))
def lanes_kind(r): # 1 double yellow, 2 centre turn lane, 3 five lanes, 4 plain street, 5 service drive
    if not r['nfc']: return 5
    if r['n'].startswith('Michigan'): return 3
    town=r['n']=='Cross St E' and r['p'][0][0]<100
    return 2 if r['lanes']==3 and r['w']>11 and not town else 1 if r['nfc']<=5 or town else 4
accum=[]
for s,i in zip(strips,own):
    r=ROADS[i]; q=s.intersection(roadD); n_=[a for a in accum if a.intersects(q)]; q=q.difference(unary_union(n_)) if n_ else q; accum.append(s)
    if q.is_empty: continue
    z=unary_union(zones[i]) if zones[i] else None; k=lanes_kind(r); sd=int(hsh(i,1)*255)
    for a in polys(q.intersection(z)) if z else []: P.append((a,1,10+k,r['paser'],sd,r['p'],C_ROAD))
    for a in polys(q.difference(z) if z else q): P.append((a,1,k,r['paser'],sd,r['p'],C_ROAD))
for a in polys(roadD.difference(unary_union(accum))): # rounded corners and bays belong to the nearest street
    j=min(rtree.query(a.buffer(12)),key=lambda j:strips[j].distance(a.centroid)); r=ROADS[own[j]]; P.append((a,1,10+lanes_kind(r),r['paser'],int(hsh(own[j],1)*255),r['p'],C_ROAD))
main=unary_union([s for s,i in zip(strips,own) if ROADS[i]['nfc'] and ROADS[i]['nfc']<=5]).buffer(4.5); gut=unary_union([p for p in polys(curb) if p.area>2]).buffer(.45).intersection(road).intersection(main).difference(rail.buffer(2)); gt=split(gut); gT=STRtree(gt); Q=[]
for (g,*a) in P:
    n_=[gt[k] for k in gT.query(g)]
    if not n_: Q.append((g,*a)); continue
    n_=unary_union(n_); Q+=[(q,*a) for q in polys(g.difference(n_))]+[(q,2,5,a[2],a[3],a[4],C_ROAD) for q in polys(g.intersection(n_))]
P=Q; log('road pieces',len(P))
def lay(items): # priority order; each item loses whatever earlier items cover
    out=[]; G=[g for g,*_ in items]; st=STRtree(G)
    for n,(g,*a) in enumerate(items):
        g=g.intersection(BX); q=[G[k] for k in st.query(g) if k<n]; g=g.difference(unary_union(q)) if q else g
        for p in polys(g): P.append((p,*a)); out.append(p)
    return out
taken=split(roadD)+split(curbD)
def cut(items): # difference against only the nearby parts of everything laid so far
    t=STRtree(taken); r=[]
    for g,*a in items: n=[taken[k] for k in t.query(g)]; r.append((g.difference(unary_union(n)) if n else g,*a))
    return r
def put(items): taken.extend(q for p in lay(cut(items)) for q in split(p))
def rnear(pt): j=min(ntree.query(pt.buffer(40)),key=lambda j:nl[j].distance(pt),default=None); return ROADS[named[j]]['p'] if j is not None else None
rt=rail.buffer(1.75,cap_style='flat').difference(road.buffer(.05)).difference(deckU); taken+=split(rt)
for p in split(curbD): P.append((p,2,1,5,int(hsh(p.centroid.x,p.centroid.y)*255),rnear(p.centroid),C_WALK))
put([(l.buffer(w/2,cap_style='square',join_style='mitre',mitre_limit=2).difference(deckU),2,0,4+int(hsh(n)*5),int(hsh(n,2)*255),[list(c) for c in l.coords],C_WALK) for n,(l,w) in sorted(enumerate(W),key=lambda a:-a[1][0].length)]); log('walks laid')
fl=[q for p in split(fill.difference(deckU)) for q in polys(p)]
put([(q,2,2,5,int(hsh(q.centroid.x)*255),rnear(q.centroid),C_WALK) for q in fl]); walkU=unary_union([p[0] for p in P if p[6]==C_WALK]); log('fill laid')
# rail bed: flat top, then shoulders. Roads win, so ballast stops at each crossing
for p in polys(rt.intersection(BX)): P.append((p,3,0,5,0,None,C_BALLAST))
put([(p,3,1,5,0,None,C_BALLAST) for p in polys(rail.buffer(3.3).difference(deckU))])
trackG=loop.buffer(3.4); inner=Polygon(loop.coords).buffer(-3.4); put([(p,3,2,5,0,trk,C_PATH) for p in polys(trackG)])
put([(g,2,3,4+int(hsh(n,5)*5),int(hsh(n,6)*255),[(o[0],o[1]),(o[0]-t[1]*30,o[1]+t[0]*30)],C_WALK) for n,(g,o,t) in enumerate(fronts)])
put([(g.difference(deckU),(2,1,3)[k],(4,7,3)[k],2+int(hsh(n,8)*5),int(hsh(n,4)*255),[(o[0],o[1]),(o[0]-o[3]*40,o[1]+o[2]*40)],C_LOT) for n,(g,(k,o,bi)) in enumerate(zip(dgeo,dmeta))]); log('driveways laid')
put([(l.buffer(1.25 if w<2 else 1.5,cap_style='round').difference(deckU).difference(river.buffer(.5)),1,8,4,int(hsh(n,2)*255),[list(c) for c in l.coords],C_PATH) for n,(l,w) in enumerate(PA)])
LI=[]
for p in polys(lot.difference(deckU)):
    js=btree.query(p.buffer(2)); t=min(((bld[i].distance(p),D['buildings'][i]['t']) for i in js),default=(9,0))[1]; gv=p.area<520 and hsh(p.centroid.x,p.centroid.y)<.4 or t in(31,33,41,42) and hsh(p.centroid.x)<.5
    LI+=[(q,3 if gv else 1,3 if gv else 6,2+int(hsh(p.centroid.x,2)*4),int(hsh(p.centroid.x,3)*255),None,C_LOT) for q in split(p)]
put(LI); lotF=unary_union([p[0] for p in P if p[6]==C_LOT]); log('lots laid')
# stalls painted on the larger lots, rows lined up with the nearest building
free0=lot.difference(unary_union([b.buffer(1.4) for b in townB])).difference(road.buffer(6)).difference(walkU.buffer(.4)); nst=0
for p in polys(free0):
    if p.area<420: continue
    i=min(btree.query(p.buffer(12)),key=lambda i:-bld[i].area,default=None)
    if i is None: continue
    rr=np.array(bld[i].minimum_rotated_rectangle.exterior.coords); e=rr[1]-rr[0]; e2=rr[2]-rr[1]; e=e if np.hypot(*e)>np.hypot(*e2) else e2; ex=e/np.hypot(*e); best=[];bax=None; prepare(p); co=np.array(p.exterior.coords)
    for ax in(ex,np.array([-ex[1],ex[0]])):
        ay=np.array([-ax[1],ax[0]]); U,V=co@ax,co@ay; us=np.arange(U.min()+.4,U.max()-2.7,2.7)
        if not len(us): continue
        for off in(0,2.5,5,7.5,10,12.5,15):
            cand=[]
            for v0 in np.arange(V.min()+off-17,V.max(),16.9):
                for dv,fc in((0,1),(11.6,-1)):
                    c=(ax*(us[:,None]+0)+ay*(v0+dv))[:,None,:]+np.array([(0,0),(2.7,0),(2.7,5.3),(0,5.3)])@np.array([ax,ay]); ok=shapely.contains(p,shapely.polygons(c)); run=[]
                    for u,o in list(zip(us,ok))+[(0,False)]:
                        if o: run.append(u)
                        else:
                            if len(run)>=4: cand.append((v0+dv,fc,run))
                            run=[]
            if sum(len(c[2]) for c in cand)>sum(len(c[2]) for c in best): best=cand; bax=(ax,ay)
    for v,fc,run in best:
        ax,ay=bax; g=lambda u,w:tuple(ax*u+ay*w)
        for u in run+[run[-1]+2.7]: line(g(u,v+.1),g(u,v+5.2),.09)
        for u in run: c=g(u+1.35,v+2.65); d=-ay*fc; stalls.append([c[0],c[1],yaw(*d),'lot']); nst+=1
log('lot stalls',nst,'all stalls',len(stalls))
# football lines on the infield
mr=np.array(Polygon(trk).minimum_rotated_rectangle.exterior.coords); a,b=mr[1]-mr[0],mr[2]-mr[1]; a,b=(a,b) if np.hypot(*a)>np.hypot(*b) else (b,a); a/=np.hypot(*a); b/=np.hypot(*b); o=np.array(Polygon(trk).centroid.coords[0]); fw,fl2=24.4,49.0; f=lambda u,v:tuple(o+a*u+b*v); log('track',round(loop.length),'m')
for v in(-fw,fw): line(f(-fl2,v),f(fl2,v),.1,3)
for u in list(np.arange(-45.72,45.8,9.144))+[-fl2,fl2]: line(f(u,-fw),f(u,fw),.1,3)
field=dict(c=[round(float(q),2) for q in o],u=[round(float(q),4) for q in a],v=[round(float(q),4) for q in b])
# crosswalks: bold bars at signals and downtown, two plain lines elsewhere
for w in D['walks']:
    if w['t']!='crosswalk_painted': continue
    for p,q in zip(w['p'],w['p'][1:]):
        L=math.dist(p,q)
        if L<3.2: continue
        d=((q[0]-p[0])/L,(q[1]-p[1])/L); n=(-d[1],d[0]); m_=((p[0]+q[0])/2,(p[1]+q[1])/2); bold=any(math.dist(m_,s)<26 for s in sig) or hsh(*m_)<.35 or abs(m_[1]-12)<14 and -60<m_[0]<112; pt=lambda s,t:(p[0]+d[0]*s+n[0]*t,p[1]+d[1]*s+n[1]*t)
        if bold:
            k=max(3,int(L/1.35))
            for j in range(k): s=(j+.5)*L/k; line(pt(s,-1.45),pt(s,1.45),.58)
        else:
            for t in(-1.35,1.35): line(pt(.2,t),pt(L-.2,t),.28)
put([(p,0,1,5,0,None,C_PARK) for p in split(inner)])
over=[] # earth that would touch the underside of a bridge deck is left out
for b in D['bridges']:
    R_=LineString([b['a'],b['b']]).buffer(b['w']/2-.05,cap_style='flat'); x0,z0,x1,z1=R_.bounds; xs=np.arange(x0-1,x1+1,.5); zs=np.arange(z0-1,z1+1,.5); XX,ZZ=np.meshgrid(xs,zs); mk_=(height(XX,ZZ)>deck_y(b,XX,ZZ)-.75).astype(np.uint8)
    for c in cv2.findContours(cv2.copyMakeBorder(mk_,1,1,1,1,cv2.BORDER_CONSTANT),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)[0]:
        if len(c)>5: over+=polys(Polygon([(xs[0]+(q[0][0]-1)*.5,zs[0]+(q[0][1]-1)*.5) for q in c]).buffer(.3).simplify(.3).intersection(R_))
taken+=over
tk=STRtree(taken)
for x in np.arange(-1551,X1+MG,64): # everything left over is lawn
    for z in np.arange(-815,Z1+MG,64):
        c=box(x,z,x+64,z+64).intersection(BX)
        if c.is_empty: continue
        n=[taken[k] for k in tk.query(c)]
        for p in polys(c.difference(unary_union(n)) if n else c): P.append((p,0,0,5,0,None,C_YARD))
log('pieces',len(P))
# ---------- lift: how high each surface sits above height() ----------
S=.5; NW,NH=int((X1-X0)/S),int((Z1-Z0)/S)
def ras(g,m=None,v=1):
    m=np.zeros((NH,NW),np.uint8) if m is None else m
    for p in polys(g): cv2.fillPoly(m,[((np.array(r.coords)-[X0,Z0])/S*16-8).round().astype(np.int32) for r in [p.exterior,*p.interiors]],v,shift=4)
    return m
dist=lambda g:np.maximum(cv2.distanceTransform(1-ras(g),cv2.DIST_L2,5)*S-.25,0)
pathU=unary_union([p[0] for p in P if p[6]==C_PATH]); rdist=dist(road); fq=dist(lotF); far=dist(unary_union([walkU,curbD,hard])); fp=dist(pathU)
def samp(a,x,z,s=S):
    u=np.clip((np.asarray(x)-X0)/s-.5,0,a.shape[1]-1.001); v=np.clip((np.asarray(z)-Z0)/s-.5,0,a.shape[0]-1.001); i=u.astype(int); j=v.astype(int); f=u-i; g=v-j; return (a[j,i]*(1-f)+a[j,i+1]*f)*(1-g)+(a[j+1,i]*(1-f)+a[j+1,i+1]*f)*g
def lift(cls,kind,x,z):
    x=np.asarray(x,float); z=np.asarray(z,float); n=len(x)
    if cls==C_ROAD: return np.full(n,.02)
    v=.15*(1-ss(.1,4,samp(far,x,z))); k=v>.002; r=np.zeros(n)
    if k.any(): r[k]=ramp(x[k],z[k])
    v=v*(1-r)+np.minimum(v,.022)*r; pv=.045*(1-ss(.1,2.5,samp(fp,x,z)))
    if cls==C_WALK: return np.maximum(v,.022)
    if cls==C_LOT: return np.maximum(v,.03)
    if cls==C_PATH: return np.maximum(v,.05)
    y=np.maximum(np.maximum(v,pv),.03*(1-ss(.1,1.5,samp(fq,x,z))))
    if cls==C_BALLAST:
        b=.02+.08*ss(.3,6,samp(rdist,x,z)); return b if kind==0 else b+(y-b)*ss(1.75,3.3,shapely.distance(shapely.points(x,z),rail))
    return y
# ---------- cut to cells, triangulate, attributes ----------
TS=192
def err(x0,z0,n): # height error if a cell of size n were two flat triangles
    g=np.arange(x0,x0+n+.1,2); h=np.arange(z0,z0+n+.1,2); a,b=np.meshgrid(g,h); H=height(a,b); f=(a-x0)/n; k=(b-z0)/n; L=np.where(f+k<=1,H[0,0]*(1-f-k)+H[0,-1]*f+H[-1,0]*k,H[-1,-1]*(f+k-1)+H[-1,0]*(1-f)+H[0,-1]*(1-k)); return np.abs(H-L).max()
cells=[]
for x in np.arange(-1551,X1+MG,8.): # cell lines sit on the 2 m height samples
    for z in np.arange(-815,Z1+MG,8.):
        if err(x,z,8)<.02: cells.append((x,z,8)); continue
        for a in(0,4):
            for b in(0,4):
                if err(x+a,z+b,4)<.03: cells.append((x+a,z+b,4))
                else: cells+=[(x+a+c,z+b+d,2) for c in(0,2) for d in(0,2)]
cells=np.array(cells); log('cells',len(cells),collections.Counter(cells[:,2].astype(int).tolist())); cb=shapely.box(cells[:,0],cells[:,1],cells[:,0]+cells[:,2],cells[:,1]+cells[:,2]); ct=STRtree(cb)
def frame(fr,tx,tz): # s along, t across a polyline, from the piece nearest each triangle centre
    p=np.array(fr,float); a=p[:-1]; d=p[1:]-a; L=np.maximum(np.hypot(*d.T),1e-6); u=d/L[:,None]; S0=np.r_[0,np.cumsum(L)[:-1]]; cx=tx.mean(1); cz=tz.mean(1)
    k=np.clip((cx[:,None]-a[:,0])*u[:,0]+(cz[:,None]-a[:,1])*u[:,1],0,L); j=np.hypot(cx[:,None]-a[:,0]-u[:,0]*k,cz[:,None]-a[:,1]-u[:,1]*k).argmin(1); g=lambda v:v[j][:,None]
    X,Z=tx-g(a[:,0]),tz-g(a[:,1]); return X*g(u[:,0])+Z*g(u[:,1])+g(S0),-X*g(u[:,1])+Z*g(u[:,0])
acc=collections.defaultdict(list); tot=collections.Counter()
def emit(geoms,mat,kind,pa,seed,fr,cls,dl=0):
    c=shapely.get_parts(shapely.constrained_delaunay_triangles(geoms)); c=c[shapely.area(c)>2e-4]
    if not len(c): return
    co=shapely.get_coordinates(c).reshape(-1,4,2)[:,:3].copy(); ar=(co[:,1,0]-co[:,0,0])*(co[:,2,1]-co[:,0,1])-(co[:,2,0]-co[:,0,0])*(co[:,1,1]-co[:,0,1]); fl=ar>0; co[fl]=co[fl][:,::-1]; tx,tz=co[...,0],co[...,1] # face up
    li=(lift(cls,kind,tx.ravel(),tz.ravel())+dl).reshape(tx.shape); s,t=frame(fr,tx,tz) if fr is not None else (np.zeros_like(tx),np.zeros_like(tx)); s=s+20; s=s-1000*np.floor(s.min(1)/1000)[:,None]
    ti=np.floor((tx.mean(1)-X0)/TS).astype(int); tj=np.floor((tz.mean(1)-Z0)/TS).astype(int); acc[mat].append((np.c_[ti,tj],np.stack([tx,tz,li,s,t],-1),np.full(len(tx),kind),np.full(len(tx),pa),np.full(len(tx),seed))); tot[mat]+=len(tx)
for p,mat,kind,pa,seed,fr,cls in P:
    for p in split(p):
        prepare(p); idx=ct.query(p,predicate='intersects')
        if not len(idx): continue
        inn=shapely.contains_properly(p,cb[idx]); ge=list(cb[idx[inn]])+[q for g in shapely.intersection(p,cb[idx[~inn]]) for q in polys(g)]
        if ge: emit(np.array(ge,dtype=object),mat,kind,pa,seed,fr,cls)
log('triangles',dict(tot))
RDt=split(roadD); LTt=split(lotF); WKt=split(walkU); trees={C_ROAD:(STRtree(RDt),RDt),C_LOT:(STRtree(LTt),LTt),C_WALK:(STRtree(WKt),WKt)}
def inside(m,c): t,g=trees[c]; q=[g[k] for k in t.query(m)]; return m.intersection(unary_union(q)) if q else Polygon()
pan=rail.buffer(1.45,cap_style='flat'); marks+=[(q,4) for p in split(pan.intersection(road.buffer(.6)).difference(deckU)) for q in [p]]+[(q,5) for q in polys(unary_union([l.buffer(1.2,cap_style='flat') for l,w in W if l.intersects(rail)]).intersection(rail.buffer(1.8)).difference(road))]
for m,k in marks+[(p,2) for p in plates]: # paint sits on its own thin layer (mat 4)
    if not BX.contains(m) or m.intersects(deckU): continue
    if k<2: a=inside(m,C_ROAD); parts=[(a,C_ROAD)]+([(inside(m,C_LOT),C_LOT)] if a.area<m.area*.5 else [])
    else: parts=[(inside(m,C_WALK),C_WALK)] if k==2 else [(m,{3:C_PARK,4:C_ROAD,5:C_BALLAST}[k])]
    for g,cls in parts:
        for p in polys(g):
            ge=[q for a in shapely.intersection(p,cb[ct.query(p,predicate='intersects')]) for q in polys(a)]
            if ge: emit(np.array(ge,dtype=object),4,k,5,int(hsh(m.centroid.x,m.centroid.y)*255),None,cls,.010)
log('lines',tot[4])
# curb faces: from road level up to the curb top, along road edges
CU=split(curbD.buffer(.03)); CT=STRtree(CU); faces=[]
for p in polys(roadD):
    for r in [p.exterior,*p.interiors]:
        c=np.array(r.coords); M=(c[1:]+c[:-1])/2; hit=np.zeros(len(M),bool); hit[np.unique(CT.query(shapely.points(M),predicate='intersects')[0])]=True
        for a,b,h in zip(c,c[1:],hit):
            L=math.dist(a,b)
            if L<.01 or not h: continue
            cu=[0,1]
            for ax in(0,1):
                lo,hi_=sorted((a[ax],b[ax]))
                if hi_-lo>1e-6: cu+=[(v-a[ax])/(b[ax]-a[ax]) for v in np.arange(math.floor((lo-1)/2)*2+1,hi_+2,2) if lo<v<hi_]
            cu=sorted(cu); d=(b-a)/L; n=np.array([-d[1],d[0]]); n=n if road.contains(Point((a+b)/2+n*.06)) else -n
            for u,v in zip(cu,cu[1:]): faces.append((*(a+(b-a)*u),*(a+(b-a)*v),*n))
F=np.array(faces); la=lift(C_WALK,1,F[:,0],F[:,1]); lb=lift(C_WALK,1,F[:,2],F[:,3]); keep=(la>.03)|(lb>.03); F=F[keep];la=la[keep];lb=lb[keep]; log('curb faces',len(F))
# ---------- write ----------
buf=[]; head=[]; off=0
def push(a):
    global off
    b=a.tobytes(); b+=b'\0'*(-len(b)%4); buf.append(b); o=off; off+=len(b); return o
for mat in sorted(acc):
    tij,V,K,PQ,SE=(np.concatenate([a[i] for a in acc[mat]]) for i in range(5)); code=tij[:,0]*1000+tij[:,1]
    for t in np.unique(code):
        k=code==t; ox,oz=X0+tij[k][0][0]*TS-16,Z0+tij[k][0][1]*TS-16; v=V[k].reshape(-1,5)
        q=np.c_[np.round((v[:,0]-ox)*256),np.round((v[:,1]-oz)*256),np.round(v[:,2]*1000),np.round(v[:,3]*32),np.round(v[:,4]*256).clip(-32000,32000),np.repeat(K[k],3),np.repeat(PQ[k],3),np.repeat(SE[k],3)].astype(np.int64); u,ix=np.unique(q,axis=0,return_inverse=True); tri=ix.reshape(-1,3)
        tri=tri[(tri[:,0]!=tri[:,1])&(tri[:,1]!=tri[:,2])&(tri[:,0]!=tri[:,2])]; big=len(u)>65535
        head.append([int(mat),float(ox),float(oz),len(u),len(tri)*3,int(big),push(u[:,0].astype(np.uint16)),push(u[:,1].astype(np.uint16)),push(u[:,3].astype(np.uint16)),push(u[:,4].astype(np.int16)),push(np.c_[u[:,2].clip(0,255),u[:,5],u[:,6],u[:,7]].astype(np.uint8)),push(tri.astype(np.uint32 if big else np.uint16))])
fo=[push(F[:,:4].astype(np.float32)),push((F[:,4:]*127).round().astype(np.int8)),push((np.c_[la,lb]*1000).round().clip(0,255).astype(np.uint8))]
h=json.dumps(dict(tiles=head,faces=[len(F),*fo])).encode(); h+=b' '*(-len(h)%4); raw=struct.pack('<I',len(h))+h+b''.join(buf); open('data/ground.bin','wb').write(gzip.compress(raw,9)); log('ground.bin',round(len(raw)/1e6,2),'MB raw')
# class and lift raster for walking, driving and placing things
O=cv2.resize(G0,(NW,NH),interpolation=cv2.INTER_NEAREST); cl=np.zeros((NH,NW),np.uint8); ras(parks,cl,5); cl[O==9]=9
for c in(C_LOT,C_PATH,C_BALLAST,C_WALK,C_ROAD):
    for p in P:
        if p[6]==c: ras(p[0],cl,c)
ras(river,cl,6); ras(deckU,cl,2); ras(rail.buffer(2.3).intersection(deckU),cl,7); ras(deckU.intersection(road),cl,1); cx=np.zeros((NH,NW),np.uint8); cv2.polylines(cx,[((np.array(l.coords)-[X0,Z0])/S*16-8).round().astype(np.int32) for l in cw],False,1,6,shift=4); cl[(cx>0)&(cl==1)]=10; ras(unary_union(bld),cl,3)
zz,xx=np.meshgrid(np.arange(NH)*S+Z0+S/2,np.arange(NW)*S+X0+S/2,indexing='ij'); lf=np.zeros((NH,NW),np.float32)
for c in np.unique(cl): k=cl==c; lf[k]=lift({10:1,3:0,6:0,9:0,5:0}.get(int(c),int(c)),0,xx[k],zz[k])
cv2.imwrite('data/surface.png',np.dstack([np.zeros_like(cl),(lf*1000).round().clip(0,255).astype(np.uint8),cl]),[cv2.IMWRITE_PNG_COMPRESSION,9])
# edge distances and leaf cover for the shaders and grass blades, 1 m
sh=(NH//2,NW//2); half=lambda a:cv2.resize(a.astype(np.float32),(sh[1],sh[0]),interpolation=cv2.INTER_AREA)
def sd(g): a=ras(g); return half((cv2.distanceTransform(1-a,cv2.DIST_L2,5)-cv2.distanceTransform(a,cv2.DIST_L2,5))*S)
hs=unary_union([walkU,curbD,roadD,lotF,pathU,deckU]+[p[0] for p in P if p[6]==C_BALLAST]); e=lambda q:(128+q*20).clip(0,255).round().astype(np.uint8); can=np.zeros(sh,np.float32)+14
for c in D['canopy']: cv2.fillPoly(can,[((np.array(c['p'])-[X0,Z0])*16).round().astype(np.int32)],float(c['c']),shift=4)
can=cv2.GaussianBlur(can,(0,0),12); rng=np.random.default_rng(4); noi=sum(cv2.resize(rng.random((sh[0]//s+2,sh[1]//s+2)).astype(np.float32),(sh[1],sh[0]),interpolation=cv2.INTER_CUBIC)*w for s,w in((60,.5),(17,.3),(6,.2)))
leaf=(can/45*(.25+1.5*noi)+.35*half(cl==9)).clip(0,1); cv2.imwrite('data/ginfo.png',np.dstack([(leaf*255).astype(np.uint8),e(sd(hs)),e(sd(road.union(deckU)))]),[cv2.IMWRITE_PNG_COMPRESSION,9])
r2=lambda L:[[a if isinstance(a,str) else round(float(a),3) for a in l] for l in L]
foot=[]
for l in tridge:
    g=LineString(l).difference(deckU.buffer(.5)); 
    for q in getattr(g,'geoms',[g]):
        i_=q.intersection(river)
        if i_.length>6: foot.append([[round(float(c),2) for c in a] for a in q.coords])
print('foot',foot)
json.dump(dict(foot=foot,fix=fix,stalls=r2(stalls),drives=r2(drives),doors=doors,stops=stops,ramps=r2(ramps),field=field,tridge=tridge,track=trk),open('data/ground.json','w'),separators=(',',':')); log({f:round(os.path.getsize('data/'+f)/1e6,2) for f in('ground.bin','surface.png','ginfo.png','ground.json')})
if os.path.isdir('/tmp/ground'): pal=np.array([[60,110,90],[70,70,70],[200,205,205],[60,80,170],[120,120,130],[110,180,120],[190,120,40],[70,40,90],[80,170,230],[60,110,130],[250,250,250]],np.uint8); cv2.imwrite('/tmp/ground/surf.png',np.clip(pal[cl].astype(float)*(.7+lf[...,None]*3),0,255).astype(np.uint8))
