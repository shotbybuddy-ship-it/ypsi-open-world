# Makes assets/trees/*: the twig and leaf card atlas and two bark sets. Usage: python3 -I tools/street_tex.py <unpacked @dgreenheck/ez-tree package> <project dir>
# Leaf sprigs: ez-tree (MIT). Bark: Poly Haven bark_willow_02 and bark_brown_02 (CC0), as shipped in ez-tree. Bare twigs are drawn here.
# Atlas channels (linear): R = brightness, G = 1 where leaf, 0 where wood, B = per-leaf variation, A = cutout. Rows: maple, oak, ash, spruce. Columns: bare, few dead leaves, half, full.
import sys,os,math,numpy as np,cv2,cairocffi as C
SRC,ROOT=sys.argv[1],sys.argv[2]; OUT=ROOT+'/assets/trees'; os.makedirs(OUT,exist_ok=True); S=512; SS=2
def sprig(n):
    a=cv2.imread(f'{SRC}/src/lib/assets/leaves/{n}_color.png',-1).astype(np.float32)/255; b,g,r,al=[a[...,i] for i in range(4)]
    lum=.3*r+.59*g+.11*b; sat=a[...,:3].max(2)-a[...,:3].min(2); leaf=np.clip((sat-.10)*9,0,1)
    if n=='pine': leaf=np.clip((g-r)*12+.3,0,1)
    m=al>.5; lum=lum/lum[m&(leaf>.5)].mean()*.55; return lum,leaf,al
SP={n:sprig(n) for n in ('ash','aspen','oak','pine')}
def twigs(seed,kind):
    r=np.random.default_rng(seed); n=S*SS; su=C.ImageSurface(C.FORMAT_ARGB32,n,n); c=C.Context(su); c.scale(n,n); c.set_line_cap(C.LINE_CAP_ROUND); pts=[]
    def grow(x,y,a,L,w,lv):
        k=max(3,int(L/.035)); seg=L/k; side=1
        for i in range(k):
            a+=r.normal(0,.10+.05*lv)+(-(a+math.pi/2))*(.05 if lv else .03); x2,y2=x+math.cos(a)*seg,y+math.sin(a)*seg; ww=w*(1-.75*i/k)
            g=r.uniform(.42,.62); c.set_source_rgba(g,g,g,1); c.set_line_width(max(ww,.0026)); c.move_to(x,y); c.line_to(x2,y2); c.stroke(); x,y=x2,y2; f=i/k
            if lv: pts.append((x,y,a))
            if lv<3 and f>(.16 if lv==0 else .1) and r.random()<(.80,.62,.40)[lv]:
                for sd in ((1,-1) if kind=='opp' and r.random()<.6 else (side,)):
                    grow(x,y,a+sd*r.uniform(.45,1.0),L*(1-.55*f)*r.uniform(.32,.60),ww*.62,lv+1)
                side=-side
            if lv and r.random()<.35: c.arc(x,y,.0032,0,7); c.set_source_rgba(.40,.40,.40,1); c.fill()
        pts.append((x,y,a))
    grow(.5,.995,-math.pi/2+r.normal(0,.05),.84,.0105,0)
    a=np.frombuffer(su.get_data(),np.uint8).reshape(n,n,4).astype(np.float32)/255; al=a[...,3]; lum=np.where(al>.01,a[...,1]/np.maximum(al,.01),.5); return [lum.copy(),np.zeros((n,n),np.float32),np.full((n,n),.5,np.float32),al.copy()],pts,r
def over(D,lum,leaf,al,cx,cy,size,rot,var,base=(.5,1.)):
    # paste a sprite with its foot at (cx,cy), pointing along rot
    n=D[0].shape[0]; h,w=lum.shape; s=size*n/h; M=np.array([[s*math.cos(rot),-s*math.sin(rot),0],[s*math.sin(rot),s*math.cos(rot),0]],np.float32); fx,fy=base[0]*w,base[1]*h; M[:,2]=[cx*n-M[0,0]*fx-M[0,1]*fy,cy*n-M[1,0]*fx-M[1,1]*fy]
    f=lambda q:cv2.warpAffine(q,M,(n,n),flags=cv2.INTER_AREA if s<.6 else cv2.INTER_LINEAR); A=f(al); A=np.clip((A-.35)*3,0,1); k=np.maximum(f(al),1e-3); L,F=f(lum*al)/k,f(leaf*al)/k
    for i,q in enumerate((L,F,var)): D[i][:]=D[i]*(1-A)+q*A
    D[3][:]=np.maximum(D[3],A)
def dead(r,lobed):
    # one curled dry leaf
    n=128; su=C.ImageSurface(C.FORMAT_ARGB32,n,n); c=C.Context(su); c.translate(n/2,n/2); c.scale(n*.46*r.uniform(.45,.95),n*.46); m=22; g=r.uniform(.35,.70)
    for i in range(m):
        a=-math.pi/2+i*2*math.pi/m; q=(1 if i%2==0 else (.62 if lobed else .9))*(1-.25*abs(math.cos(a)))*r.uniform(.85,1.05); (c.line_to if i else c.move_to)(math.cos(a)*q,math.sin(a)*q)
    c.close_path(); gr=C.LinearGradient(-1,0,1,0); gr.add_color_stop_rgba(0,g*.6,g*.6,g*.6,1); gr.add_color_stop_rgba(.5,g,g,g,1); gr.add_color_stop_rgba(1,g*1.25,g*1.25,g*1.25,1); c.set_source(gr); c.fill(); c.set_source_rgba(g*.5,g*.5,g*.5,1); c.set_line_width(.07); c.move_to(0,1); c.line_to(0,-.8); c.stroke()
    a=np.frombuffer(su.get_data(),np.uint8).reshape(n,n,4).astype(np.float32)/255; al=a[...,3]; return a[...,1]/np.maximum(al,.02),np.ones((n,n),np.float32),al.copy()
ROWS=[('aspen',False,'opp',.25,(16,48)),('oak',True,'alt',.28,(15,42)),('ash',False,'opp',.29,(16,46)),('pine',False,'alt',.60,(9,9))]
at=np.zeros((S*4,S*4,4),np.float32)
for ri,(name,lob,kind,sz,cnt) in enumerate(ROWS):
    for ci in range(4):
        if name=='pine':
            # drooping spruce bough, four different ones
            D,pts,r=twigs(900+ci,'opp'); D[3][:]=0; D[0][:]=.3
            for k in range(20):
                t=k/19; y=.98-.62*t; sd=1 if k%2 else -1; over(D,*SP['pine'],.5+sd*.01,y,r.uniform(.34,.46)*(1.05-.35*t),sd*r.uniform(.55,1.15)*(1-.75*t)+r.normal(0,.08),r.random())
        else:
            D,pts,r=twigs(100+ri*10,kind)
            if ci==1:
                for k in range(34): x,y,a=pts[r.integers(len(pts))]; over(D,*dead(r,lob or ri==0),x+r.normal(0,.004),y+.012,r.uniform(.040,.066),r.normal(0,.5)+math.pi,r.random(),(.5,.95))
            if ci>1:
                P=[p for p in pts if p[1]<.86]
                for k in range(cnt[ci-2]): x,y,a=P[r.integers(len(P))]; x=min(.82,max(.18,x)); y=min(.9,max(.29,y)); over(D,*SP[name],x,y,sz*r.uniform(.7,1.1),(a+math.pi/2)*.8+r.normal(0,.35),r.random())
        n=S*SS; Y,X=np.mgrid[0:n,0:n]/n; e=np.clip(np.minimum(np.minimum(X,1-X),Y)/.012,0,1); D[3]*=e
        cell=np.dstack([cv2.resize(q,(S,S),interpolation=cv2.INTER_AREA) for q in D]); at[ri*S:ri*S+S,ci*S:ci*S+S]=cell
# spread colour under the transparent parts so mipmaps do not get dark rims
rgb,al=at[...,:3].copy(),at[...,3]; w=al[...,None].copy(); acc=rgb*w; 
fill=rgb.copy(); 
for s in (2,6,18,50): b=cv2.GaussianBlur(np.dstack([acc,w]),(0,0),s); m=(al<.05)&(b[...,3]>1e-4); q=b[...,:3]/np.maximum(b[...,3:],1e-5); fill=np.where((m&(fill[...,2]==rgb[...,2]))[...,None],q,fill) if s==2 else np.where((m&(prev<=1e-4))[...,None],q,fill); prev=b[...,3] if s==2 else np.maximum(prev,b[...,3])
cv2.imwrite(OUT+'/cards.webp',(np.dstack([fill[...,2],fill[...,1],fill[...,0],al]).clip(0,1)*255).astype(np.uint8),[cv2.IMWRITE_WEBP_QUALITY,80])
for a,b in (('willow','barkA'),('oak','barkB')):
    c=cv2.imread(f'{SRC}/src/lib/assets/bark/{a}_color_1k.jpg').astype(np.float32); ao=cv2.imread(f'{SRC}/src/lib/assets/bark/{a}_ao_1k.jpg',0).astype(np.float32)[...,None]/255; g=c.mean(2,keepdims=True); c=(g+(c-g)*(.62 if a=='willow' else .42))*(.35+.65*ao)
    if a=='oak': c=c*np.array([1.06,1.,.97])
    c*=112/c.mean(); cv2.imwrite(f'{OUT}/{b}.webp',c.clip(0,255).astype(np.uint8),[cv2.IMWRITE_WEBP_QUALITY,78]); cv2.imwrite(f'{OUT}/{b}_n.webp',cv2.resize(cv2.imread(f'{SRC}/src/lib/assets/bark/{a}_normal_1k.jpg'),(512,512),interpolation=cv2.INTER_AREA),[cv2.IMWRITE_WEBP_QUALITY,84])
print({f:os.path.getsize(OUT+'/'+f)//1000 for f in os.listdir(OUT)})
