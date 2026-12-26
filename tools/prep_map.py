# raw public map layers -> data/map.json in world metres (x east, z south; origin 29 E Cross St)
import json,math,collections
O=(42.24607,-83.60992); KX=111320*math.cos(math.radians(O[0])); KZ=111070
P=lambda c:[round((c[0]-O[1])*KX,2),round(-(c[1]-O[0])*KZ,2)]
load=lambda n:json.load(open(f'raw/{n}.geojson'))['features']
def lines(f):
    g=f['geometry']; return [] if not g else [g['coordinates']] if g['type']=='LineString' else g['coordinates']
def polys(f):
    g=f['geometry']; return [] if not g else [g['coordinates'][0]] if g['type']=='Polygon' else [p[0] for p in g['coordinates']]
def simp(p,e):
    if len(p)<3: return p
    a,b=p[0],p[-1]; L=math.dist(a,b); m,k=0,0
    for i in range(1,len(p)-1):
        d=abs((b[0]-a[0])*(a[1]-p[i][1])-(a[0]-p[i][0])*(b[1]-a[1]))/L if L>1e-6 else math.dist(a,p[i])
        if d>m: m,k=d,i
    return simp(p[:k+1],e)[:-1]+simp(p[k:],e) if m>e else [a,b]
area=lambda p:sum(p[i][0]*p[(i+1)%len(p)][1]-p[(i+1)%len(p)][0]*p[i][1] for i in range(len(p)))/2
B=[]
for f in load('buildings'):
    q=f['properties']
    if q.get('demolished'): continue
    for r in polys(f):
        p=[P(c) for c in r][:-1]; n=len(p); k=max(range(n),key=lambda i:math.dist(p[0],p[i])); p=simp(p[:k+1],.35)[:-1]+simp(p[k:]+[p[0]],.35)[:-1]
        if len(p)<3 or abs(area(p))<9: continue
        if area(p)<0: p.reverse()
        B.append(dict(id=q['building_id'],p=p,h=round((q['median_hgt'] or 0)*.3048,1),st=q['stories'],yr=q['year_built'],t=q['build_type'],a=q['address'],nr=q['nonres_sqft'] or 0,hu=q['housing_units'] or 0))
pave={f['properties']['pr']:(f['properties']['paser'],f['properties']['lanes'],f['properties']['surface']) for f in load('pave')}
RD=[]
for f in load('roads'):
    q=f['properties']; pv=pave.get(q['pr'])
    for l in lines(f): RD.append(dict(n=q['road_name'],p=simp([P(c) for c in l],.25),nfc=q['nfc'],pr=q['pr'],ramp=q['ramp'],paser=pv and pv[0],lanes=pv and pv[1]))
J=dict(origin=O,buildings=B,roads=RD,walks=[dict(p=simp([P(c) for c in l],.15),t=f['properties']['catetitle'],w=f['properties']['width']) for f in load('walks') for l in lines(f)],rail=[dict(p=simp([P(c) for c in l],.2),n=f['properties']['fename']) for f in load('rail') for l in lines(f)],river=[dict(p=simp([P(c) for c in l],.4),t=f['properties']['type']) for f in load('river') for l in lines(f)],parks=[dict(n=f['properties']['name'],p=simp([P(c) for c in r],.5)) for f in load('parks') for r in polys(f)],trails=[dict(p=simp([P(c) for c in l],.3),n=f['properties']['trail_name'],on=f['properties']['onroad']) for f in load('trails') for l in lines(f)],signals=[P(f['geometry']['coordinates'])+[f['properties'].get('signal')] for f in load('nodes')],bridges=[dict(p=P(f['geometry']['coordinates']),**{k:f['properties'].get(k) for k in('featint','facility','item43','yearbuilt','lanes','clear_rdwy')}) for f in load('bridges')],canopy=[dict(p=simp([P(c) for c in r],1),c=round(f['properties']['canopy_pct'] or 0)) for f in load('canopy') for r in polys(f)])
json.dump(J,open('data/map.json','w'),separators=(',',':'))
print({k:len(v) for k,v in J.items()}); print('types',collections.Counter(b['t'] for b in B)); print('walk types',collections.Counter(w['t'] for w in J['walks'])); print('roads',sorted({r['n'] or '-' for r in RD})); print('rail',[(r['n'],r['p'][0],r['p'][-1]) for r in J['rail']]); print('bridges',J['bridges']); print('parks',[(p['n']) for p in J['parks']]); print('h',collections.Counter(round(b['h']/3)*3 for b in B))

# the published rail centre line cuts the corner of the Depot (90 Maple); bow it 5.5 m west so trains clear the building
BOW=[[-32.82,-149.29],[-7.86,-118.03],[-1.62,-108.94],[3.76,-99.16],[9.14,-89.37],[15.3,-80.22],[44.0,-44.27],[51.57,-36.24],[59.92,-28.83],[68.26,-21.42],[75.75,-13.32],[95.06,10.86]]
for r in J['rail']:
    if math.dist(r['p'][-1],BOW[-1])<1 and math.dist(r['p'][0],BOW[-1])>200: r['p']=[p for p in r['p'] if p[0]<-33.5]+BOW
# ---------- bake: river, terrain height, ground type, road widths ----------
import numpy as np,cv2
X0,Z0,X1,Z1=-1380,-640,580,820; SS=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
R=[r['p'] for r in J['river']]; west=R[4]; east=R[0][::-1]+R[2][::-1][1:]+R[3][::-1][1:]
clip=lambda L:[p for p in L if Z0-500<p[1]<Z1+300 and p[0]>-1300]
west,east=clip(west),clip(east); RIV=west+east[::-1]
S=1; W,H=int((X1-X0)/S),int((Z1-Z0)/S); T=lambda p,s=S:np.array([[(a[0]-X0)/s*16,(a[1]-Z0)/s*16] for a in p]).round().astype(np.int32)
def fill(p,s=S,shape=None): m=np.zeros(shape or (H,W),np.uint8); cv2.fillPoly(m,[T(p,s)],1,shift=4); return m
def draw(m,p,w,v,s=S): cv2.polylines(m,[T(p,s)],False,v,max(1,int(round(w/s))),shift=4)
river=fill(RIV); bld=np.zeros((H,W),np.uint8); nonres=np.zeros((H,W),np.uint8)
B=[b for b in J['buildings'] if any(X0<q[0]<X1 and Z0<q[1]<Z1 for q in b['p'])]
for b in B: cv2.fillPoly(bld,[T(b['p'])],1,shift=4); (b['nr']>0 or b['t'] in(11,13,14,21,23,31,33,41,51,53,61,63,65,71,92,93,95)) and cv2.fillPoly(nonres,[T(b['p'])],1,shift=4)
walk=np.full((H,W),255,np.uint8)
for w in J['walks']:
    if w['t']=='sidewalk': draw(walk,w['p'],1,0)
dw=cv2.distanceTransform(walk,cv2.DIST_L2,5); db=cv2.distanceTransform(1-bld,cv2.DIST_L2,5)
at=lambda m,p:m[min(H-1,max(0,int(p[1]-Z0))),min(W-1,max(0,int(p[0]-X0)))]
RD=[]
for r in J['roads']:
    if not any(X0-60<q[0]<X1+60 and Z0-60<q[1]<Z1+60 for q in r['p']): continue
    P2=[]; 
    for a,b in zip(r['p'],r['p'][1:]):
        n=max(1,int(math.dist(a,b)/6)); P2+=[(a[0]+(b[0]-a[0])*k/n,a[1]+(b[1]-a[1])*k/n) for k in range(n)]
    d=sorted(at(dw,p) for p in P2)[len(P2)//2]; bd=sorted(at(db,p) for p in P2)[len(P2)//2]; ln=r['lanes'] or (1 if r['ramp'] else 2); base={1:5.0,2:8.6,3:12.2,4:15.6,5:18.5}.get(int(ln),8.6)
    if r['n'] in('Michigan Ave W','Michigan Ave E'): base=17.5
    if r['nfc']==0: base=6
    if d<16: base=min(base,max(5,2*(d-1.15)))
    r=dict(n=r['n'],p=r['p'],w=round(float(base),1),lanes=int(ln),nfc=r['nfc'],paser=r['paser'] or (3 if (int(abs(r['p'][0][0]*7+r['p'][0][1]*3))%3) else 5),town=int(bd<14)); RD.append(r)
road=np.zeros((H,W),np.uint8)
for r in RD: draw(road,r['p'],r['w'],1)
rail=np.zeros((H,W),np.uint8); [draw(rail,r['p'],5,1) for r in J['rail']]
flood=np.zeros((H,W),np.uint8)
for p in J['parks']:
    if p['n'] in('Riverside Park','Frog Island Park','Waterworks Park'): cv2.fillPoly(flood,[T(p['p'])],1,shift=4)
hard=cv2.dilate(((bld|cv2.dilate(rail,np.ones((9,9),np.uint8)))>0).astype(np.uint8),np.ones((13,13),np.uint8)); drv=cv2.distanceTransform(1-river,cv2.DIST_L2,5)
flood=((flood|(drv<15))&(1-hard)).astype(np.uint8)
# base ground: level at Depot Town, a bluff west of the river, rising to the highest point at the water tower (heights are estimated)
gx,gz=np.meshgrid(np.arange(W)+X0+.5,np.arange(H)+Z0+.5); cx=np.interp(gz[:,0],[p[1] for p in sorted(west,key=lambda q:q[1])],[p[0] for p in sorted(west,key=lambda q:q[1])])[:,None]
wd=cx-gx; base=np.where(wd>0,5.2*SS(15,95,wd)+16.5*SS(230,1010,wd),3.6*SS(260,620,-wd)-.0*wd)
base-=2.2*SS(230,620,gz)*(wd<0); base+=.9*SS(330,620,gz)*(wd>0); base=cv2.GaussianBlur(base.astype(np.float32),(0,0),14)
df=cv2.distanceTransform(1-flood,cv2.DIST_L2,5); fl=np.minimum(base,-4.2+.25*np.sin(gx*.05)*np.cos(gz*.06)); h=fl+(base-fl)*SS(1,24,df)
keep=np.zeros((H,W),np.uint8); BR=[]
for r in RD:
    if r['n'] and not r['n'].startswith('Water') : draw(keep,r['p'],r['w']+7,1)
draw_r=[draw(keep,r['p'],8,1) for r in J['rail']]
dk=cv2.distanceTransform(1-keep,cv2.DIST_L2,5); emb=cv2.GaussianBlur(base,(0,0),6); h=emb+(h-emb)*SS(1,15,dk); h=cv2.GaussianBlur(h.astype(np.float32),(0,0),2.2)
bank=np.where(river>0,0,np.clip(drv/6.5,0,1)); inn=cv2.distanceTransform(river,cv2.DIST_L2,5); bed=-6.0-2.0*SS(0,7,inn); top=np.where(river>0,-6.0,h); h=np.where(river>0,bed,-6.0+(h+6.0)*SS(0,1,bank))
# bridges: where a road or the railroad crosses the water
def crossings(lines,kind):
    for r in lines:
        for a,b in zip(r['p'],r['p'][1:]):
            L=math.dist(a,b); n=int(L)+1; on=[i for i in range(n+1) if X0+2<(q:=(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n))[0]<X1-2 and Z0+2<q[1]<Z1-2 and at(river,q)]
            if not on: continue
            f=lambda i:(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n); BR.append([kind,r.get('n'),f(max(0,on[0]-11)),f(min(n,on[-1]+11)),r.get('w',4.5)])
crossings([r for r in RD if r['n']],'road'); crossings(J['rail'],'rail')
G={}
for k,n,a,b,w in BR: G.setdefault((k,(n or '').split(' ')[0]),[]).append((a,b,w))
BR=[]
for (k,n),v in G.items(): # merge pieces into one deck
    pts=[p for a,b,_ in v for p in(a,b)]; a,b=max(((p,q) for p in pts for q in pts),key=lambda t:math.dist(*t)); w=max(x[2] for x in v); y=lambda p:float(at(base,p)); BR.append(dict(k=k,n=n,a=[round(c,2) for c in a],b=[round(c,2) for c in b],w=round(w+(0 if k=='rail' else 5.4),1),road=w,ya=round(y(a)+.05,2),yb=round(y(b)+.05,2)))
    m=np.zeros((H,W),np.uint8); 
    for p,yy in((a,y(a)),(b,y(b))): # bring the banks up to the deck ends
        q=np.hypot(gx-p[0],gz-p[1]); f=1-SS(w*.55+3,w*.55+13,q); f=np.where(drv<2.5,0,f); h=h*(1-f)+(yy)*f
print('bridges',BR)
# ground types: 0 yard 1 road 2 sidewalk 3 building 4 paved lot 5 park 6 water 7 rail ballast 8 path 9 bank 10 crosswalk
s=np.zeros((H,W),np.uint8); dn=cv2.distanceTransform(1-nonres,cv2.DIST_L2,5); dr=cv2.distanceTransform(1-((bld>0)&(nonres==0)).astype(np.uint8),cv2.DIST_L2,5)
s[(dn<30)&(dn<dr*1.3)&(gx>-760)]=4; s[(dn<17)&(dn<dr*1.3)&(gx<=-760)]=4
for p in J['parks']: cv2.fillPoly(s,[T(p['p'])],5,shift=4)
s[drv<9]=9; [draw(s,r['p'],5.2,7) for r in J['rail']]
for t in J['trails']:
    if t['on'] in(None,' ','None') or 'Path' in str(t['on']) or 'Off' in str(t['on']): draw(s,t['p'],3,8)
for w in J['walks']:
    if w['t']=='sidewalk': draw(s,w['p'],2.0,2)
for r in RD: draw(s,r['p'],r['w'],1)
for w in J['walks']:
    if w['t']!='sidewalk': draw(s,w['p'],3,10)
s[river>0]=6; s[bld>0]=3
cv2.imwrite('data/ground.png',s); g=cv2.resize(h.astype(np.float32),(W//2,H//2),interpolation=cv2.INTER_AREA); e=np.clip((g+12)/48*65535,0,65535).astype(np.uint16); cv2.imwrite('data/height.png',np.dstack([np.zeros_like(e,np.uint8),(e&255).astype(np.uint8),(e>>8).astype(np.uint8)]))
for b in B: b['nr']=int(b['nr']); b['c']=[round(sum(q[i] for q in b['p'])/len(b['p']),1) for i in(0,1)]; b.pop('id')
json.dump(dict(bounds=[X0,Z0,X1,Z1],origin=O,buildings=B,roads=RD,walks=[w for w in J['walks'] if X0<w['p'][0][0]<X1 and Z0<w['p'][0][1]<Z1],rail=[r['p'] for r in J['rail']],west=west,east=east,parks=J['parks'],trails=[t['p'] for t in J['trails'] if t['on'] in(None,' ','None') or 'Path' in str(t['on'])],signals=[q[:2] for q in J['signals'] if q[2]],nodes=[q[:2] for q in J['signals']],bridges=BR,canopy=J['canopy']),open('data/world.json','w'),separators=(',',':'))
import os; print({f:round(os.path.getsize('data/'+f)/1e6,2) for f in os.listdir('data')},'buildings',len(B),'roads',len(RD),'signals',sum(1 for q in J['signals'] if q[2]),'h',h.min(),h.max())
pal=np.array([[90,140,120],[90,90,90],[200,205,205],[60,80,170],[130,130,140],[110,180,120],[190,120,40],[70,70,80],[150,170,180],[60,110,130],[240,240,240]],np.uint8); sh=np.clip(.75+(np.roll(h,3,0)-h+np.roll(h,3,1)-h)*.12,.35,1.3); cv2.imwrite('shots/ground.jpg',np.clip(pal[s]*sh[...,None],0,255).astype(np.uint8)[::1,::1])
