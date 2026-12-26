# Builds every surface texture in assets/tex. Mostly photographs from ambientCG.com (CC0 1.0), taken from the public GitHub copy
#   git clone --filter=blob:none --no-checkout --depth 1 https://github.com/PatrickJnr/cc0-texture-pack.git <SRC>
# recoloured, re-laid to real sizes (brick 2 m, siding 1 m ...) and aged here. Joints, shingles, blocks and decals are drawn by code over photo material.
# Usage: SRC=<clone> python3 tools/textures.py [name ...]     needs numpy opencv-python lz4 texture2ddecoder
# Colour maps: sRGB webp. "_n" maps: R,G = tangent normal x,y (OpenGL), B = roughness factor (0.5 = the material's own value).
import numpy as np, cv2, os, sys, struct, subprocess, math
SRC=os.environ.get('SRC','/tmp/dl/g_cc0-texture-pack/r'); OUT=os.environ.get('OUT','assets/tex'); N=1024; ONLY=set(sys.argv[1:]); CACHE='/tmp/look/src'; os.makedirs(CACHE,exist_ok=True)
# ---------- reading the source photos (.vtex_c = block-compressed image with a small header) ----------
def vtex(d):
    import lz4.block, texture2ddecoder as T
    o=8+struct.unpack_from('<I',d,8)[0]; n=struct.unpack_from('<I',d,12)[0]
    for i in range(n):
        p=o+i*12
        if d[p:p+4]==b'DATA': s=p+4+struct.unpack_from('<I',d,p+4)[0]
    w,h,_,fmt,mips=struct.unpack_from('<HHHBB',d,s+20); eo,ec=struct.unpack_from('<II',d,s+32); comp=None; e=s+32+eo
    for i in range(ec):
        t,off,ln=struct.unpack_from('<III',d,e+i*12)
        if t==4: q=e+i*12+4+off; _,mo,m=struct.unpack_from('<III',d,q); comp=struct.unpack_from('<%dI'%m,d,q+4+mo)
    full=((w+3)//4)*((h+3)//4)*{1:8,2:16,20:16,27:8}[fmt]; raw=d[-(comp[0] if comp else full):]
    if comp and comp[0]<full: raw=lz4.block.decompress(raw,uncompressed_size=full)
    f={1:T.decode_bc1,2:T.decode_bc3,20:T.decode_bc7,27:T.decode_bc4}[fmt]; return np.frombuffer(f(raw,w,h),np.uint8).reshape(h,w,4)[:,:,[2,1,0,3]]
LIST=None
def raw(name,kind,i=0):
    global LIST
    if LIST is None: LIST=subprocess.check_output(['git','-C',SRC,'ls-tree','-r','--name-only','HEAD'],text=True).split('\n')
    t=[x for x in LIST if x.split('/')[-1].startswith(f'{name}_{kind}')][i]; p=f'{CACHE}/{t.split("/")[-1]}'
    if not os.path.exists(p): open(p,'wb').write(subprocess.check_output(['git','-C',SRC,'show','HEAD:'+t]))
    return vtex(open(p,'rb').read())
def photo(name,n=N,i=0): return cv2.resize(raw(name,'color',i)[:,:,:3],(n,n),interpolation=cv2.INTER_AREA).astype(np.float32)/255
def photon(name,n=N):  # normals are stored hemi-octahedral in R,G; the picture's y runs down
    a=raw(name,'normal').astype(np.float32)/127.5-1; x=(a[...,0]+a[...,1])/2; y=(a[...,0]-a[...,1])/2; z=np.maximum(1-abs(x)-abs(y),.05); v=np.dstack([x,y,z]); v/=np.linalg.norm(v,axis=2,keepdims=True)
    v=cv2.resize(v,(n,n),interpolation=cv2.INTER_AREA); return v/np.linalg.norm(v,axis=2,keepdims=True)
# ---------- helpers ----------
def noise(beta=1.0,lo=1,hi=512,seed=0,n=N,ax=1.0,ay=1.0):
    r=np.random.default_rng(seed); f=np.fft.fft2(r.standard_normal((n,n))); fx=np.fft.fftfreq(n)*n*ax; fy=np.fft.fftfreq(n)*n*ay
    k=np.hypot(*np.meshgrid(fx,fy)); m=(k>=lo)&(k<=hi); g=np.zeros_like(k); g[m]=k[m]**(-beta); o=np.real(np.fft.ifft2(f*g)); return ((o-o.mean())/o.std()).astype(np.float32)
def fromheight(h,s):
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*s; dy=(np.roll(h,-1,0)-np.roll(h,1,0))*s; l=np.sqrt(dx*dx+dy*dy+1); return np.dstack([-dx/l,dy/l,1/l])
def addn(a,b): v=np.dstack([a[...,0]+b[...,0],a[...,1]+b[...,1],a[...,2]*b[...,2]]); return v/np.linalg.norm(v,axis=2,keepdims=True)
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4); srgb=lambda c:np.where(c<=.0031308,c*12.92,1.055*np.clip(c,1e-6,None)**(1/2.4)-.055)
lum=lambda c:(c@np.array([.2126,.7152,.0722],np.float32))[...,None]
def wide(c,r):  # very wide wrap-around blur, done small
    n=128; f=c.shape[0]/n; a=np.atleast_3d(cv2.resize(c,(n,n),interpolation=cv2.INTER_AREA)); a=np.tile(a,(3,3,1)); a=np.atleast_3d(cv2.GaussianBlur(a,(0,0),r/f))[n:2*n,n:2*n]; a=np.pad(a,((2,2),(2,2),(0,0)),'wrap'); k=int(2*f); return np.atleast_3d(cv2.resize(a,None,fx=f,fy=f,interpolation=cv2.INTER_CUBIC))[k:k+c.shape[0],k:k+c.shape[1]]
def flat(c,r=140,k=.8):  # takes out large lighting patches from a photo (they make tiles show)
    b=wide(c,r); m=c.mean((0,1)); return c*(1-k)+k*c*m/np.maximum(b,1e-3)
def tone(c,mean,sat=1.0,con=1.0):  # work in linear light: set the average colour (sRGB 0-255), saturation and contrast
    c=lin(np.clip(c,0,1)); L=lum(c); c=L+(c-L)*sat; c=c/np.maximum(c.mean((0,1)),1e-4); c=np.maximum(1+(c-1)*con,.03); return np.clip(srgb(c*lin(np.array(mean,np.float32)/255)),0,1).astype(np.float32)
def rough(c,k=.9,inv=1):  # shiny where the photo is dark and smooth, dull where light
    L=lum(c)[...,0].astype(np.float32); h=L-wide(L,24)[...,0]; return np.clip(.5+inv*k*h,.2,.85)
def save(name,c,nm=None,ro=None,q=80,nq=84,nn=None,k=1.0):
    cv2.imwrite(f'{OUT}/{name}.webp',(np.clip(c,0,1)*255+.5).astype(np.uint8)[:,:,::-1],[cv2.IMWRITE_WEBP_QUALITY,q])
    if nm is not None:
        nm=nm.copy(); nm[...,:2]*=k; o=np.dstack([nm[...,0]*.5+.5,nm[...,1]*.5+.5,ro if ro is not None else np.full(nm.shape[:2],.5)])
        if nn: o=cv2.resize(o.astype(np.float32),(nn,nn),interpolation=cv2.INTER_AREA)
        cv2.imwrite(f'{OUT}/{name}_n.webp',(np.clip(o,0,1)*255+.5).astype(np.uint8)[:,:,::-1],[cv2.IMWRITE_WEBP_QUALITY,nq])
R=np.random.default_rng(11); Y,X=np.mgrid[0:N,0:N].astype(np.float32); JOB={}
job=lambda f:JOB.setdefault(f.__name__,f)
def cells(cols,rows,off=.5,j=0,seed=3):  # running layout: returns distance to the joint in px, row, column
    jx=noise(1,6,60,seed)*j; jy=noise(1,6,60,seed+1)*j; bh=N/rows; bw=N/cols; y=(Y+jy)%N; r=np.floor(y/bh).astype(int)%rows; o=(np.arange(rows)*off%1) if np.isscalar(off) else np.array(off); x=(X+jx+o[r]*bw)%N; c=np.floor(x/bw).astype(int)%cols
    return np.minimum(np.minimum(x%bw,bw-x%bw),np.minimum(y%bh,bh-y%bh)),r,c,(x%bw)/bw,(y%bh)/bh
def pick(img,r,c,seed,rot=False):  # gives every block its own piece of the photo
    g=np.random.default_rng(seed); ox=g.integers(0,N,(64,64)); oy=g.integers(0,N,(64,64)); return img[(Y.astype(int)+oy[r,c])%N,(X.astype(int)+ox[r,c])%N]
# ---------- the materials ----------
@job
def brick():   # old soft-burnt brick, 27 courses in 2 m
    c=flat(photo('bricks013'),42,.75); red=np.clip((c[...,0]-c[...,1])*7+.15,0,1)[...,None]; mor=lum(c)*np.array([1.02,1.0,.955]); c=tone(c,(124,98,88),.80,1.15); mor=tone(mor,(124,119,111),1,1); k=red*.8+.2; c=c*k+mor*(1-k)
    save('brick',c,photon('bricks013'),rough(c,.8),82,86,k=1.05)
@job
def brickpaint():   # the same wall under several coats of paint, flaking
    c0=flat(photo('bricks013'),120,.7); n=photon('bricks013'); L=lum(c0)[...,0]; hi=L-cv2.GaussianBlur(L,(0,0),12)
    g=.80+.05*np.clip(hi*4,-1,1)+.012*noise(1.1,2,40,43)+.010*noise(.4,60,400,44); c=np.dstack([g,g*.992,g*.972]); n[...,:2]*=.62; save('brickpaint',c,n,.5+.04*noise(1,4,60,47),82,86)
@job
def stone():   # squared limestone, 2.4 m
    c=flat(photo('bricks008'),160,.6); c=tone(c,(160,155,144),.62,1.45); save('stone',c,photon('bricks008'),rough(c,.6),82,86,k=1.15)
@job
def asphalt():   # aggregate shown 4x per 5 m tile by the shader, so this photo spans about 1.25 m
    c=flat(photo('asphalt015'),60,1); c=tone(c,(99,98,96),.35,1.0); save('asphalt',c,photon('asphalt015'),rough(c,.7,1),76,80,k=.8)
@job
def concrete():   # broom-finished, worn, 3 m. No joints: ground.js draws them where the real walks have them
    a=flat(photo('concrete024'),120,.8); b=flat(photo('concrete036'),160,.8); f=flat(photo('asphalt004'),80,1); a=tone(a,(150,147,140),.5,1.5); b=tone(b,(150,146,137),.45,.55); m=np.clip(.5+.4*noise(1.2,1,10,51),0,1)[...,None]*.75; c=a*(1-m)+b*m; c*=1+(lum(tone(f,(128,128,128),0,1))/.5-1)*.55
    save('concrete',c,addn(photon('concrete024'),photon('asphalt004')*np.array([.5,.5,1])),rough(c,.5),80,80)
@job
def paver():   # street brick, 1.6 m
    c=flat(photo('pavingstones092'),120,.8); c=tone(c,(124,93,82),.85,1.15); save('paver',c,photon('pavingstones092'),rough(c,.7),80,82)
@job
def grass():   # tired Michigan lawn: two turf photos, dry blades, thin spots
    a=flat(photo('grass001'),60,1); b=flat(photo('grass004'),60,1); g=flat(photo('ground037'),90,.85); a=tone(a,(80,88,52),.55,1.15); b=tone(b,(106,106,70),.50,1.2); g=tone(g,(108,102,78),.55,1.0); m=np.clip(.5+.45*noise(1.1,2,40,61)+.15*noise(.6,40,200,62),0,1)[...,None]; t=np.clip((noise(1.1,2,60,63)-.9)*1.2,0,1)[...,None]*.7
    c=a*(1-m)+b*m; c=c*(1-t)+g*t; save('grass',c,addn(photon('grass001')*np.array([.7,.7,1]),photon('grass004')*np.array([.6,.6,1])),rough(c,.4),78,78,512)
@job
def gravel(): c=flat(photo('gravel004'),70,1); c=tone(c,(122,117,109),.8,1.0); save('gravel',c,photon('gravel004'),rough(c,.4),76,78,512)
@job
def dirt():
    a=flat(photo('ground046'),120,.6); b=flat(photo('gravel004'),60,1); a=tone(a,(110,96,79),.8,1.2); b=tone(b,(118,108,95),.5,.8); m=np.clip((lum(b)[...,0]-.46)*5,0,1)*np.clip(noise(1,2,30,66)*.6+.2,0,1); c=a*(1-m[...,None])+b*m[...,None]
    save('dirt',c,addn(photon('ground046'),photon('gravel004')*np.dstack([m,m,m*0+1])),rough(c,.4),78,78,512)
@job
def shingle():   # 3-tab asphalt shingle, 14 courses in 2 m, granules from an asphalt photo
    gr=flat(photo('asphalt015'),50,1); d,r,c,fx,fy=cells(7,14,[i*.37%1 for i in range(14)],.5,71); g2=np.random.default_rng(12); v=g2.random((14,7)); w=g2.random((14,7)); t=1+.30*(v[r,c]-.5)+.12*(w[r,c]>.86)-.14*(w[r,c]<.10)
    gc=lum(tone(gr,(104,103,101),.3,.75)); hue=1+(w[r,c][...,None]-.5)*np.array([.07,.01,-.06]); wear=np.clip(noise(1.1,2,70,72)*.5,-1,1); slot=np.clip(1-(np.minimum(fx,1-fx)*N/7-1.2)/1.6,0,1); butt=np.clip((fy-.955)/.02,0,1); shade=1-.20*np.clip(1-fy*7,0,1)
    k=gc*(t*(1-.62*slot)*(1-.55*butt)*shade*(1+.07*wear))[...,None]*hue; k=k*np.array([1.0,.985,.96]); h=fy*2.2-slot*1.6; save('shingle',k,addn(photon('asphalt015')*np.array([.7,.7,1]),fromheight(cv2.GaussianBlur(h.astype(np.float32),(0,0),.8),.9)),.5+.05*wear,80,80,512)
@job
def siding():   # painted wood clapboard, 8 boards in 1 m; near white so the wall colour comes from the model
    a=raw('woodsiding009','color')[:,:,:3].astype(np.float32)/255; a=cv2.resize(a,(N,N),interpolation=cv2.INTER_AREA); L=lum(lin(flat(a,40,.9))); L=L/L.mean(); L=1+(L-1)*np.where(L>1,.30,.62); c=srgb(np.clip(.60*L,0,1))*np.array([1,.99,.965]); c*=(1+.012*noise(.8,2,300,84,ax=.06))[...,None]; save('siding',c,photon('woodsiding009'),.5+.03*noise(1,3,60,85),82,82,k=.8)
@job
def wood(): c=flat(photo('planks004'),120,.6); c=tone(c,(118,105,90),.6,1.35); save('wood',c,photon('planks004'),rough(c,.6),80,80,512)
@job
def bark():   # deep-furrowed grey bark (maple, ash, cottonwood)
    n1=noise(1.05,4,220,91,ax=.30,ay=1); n2=noise(.9,14,420,92,ax=.45,ay=1); wx=noise(1.4,1,10,93)*16; ridge=1-abs(n1); q=np.clip(ridge*.7+.25,-1,1); q=q[Y.astype(int),((X+wx)%N).astype(int)]; h=q+.18*n2+.10*noise(.3,60,500,94)
    L=.5+.5*np.clip(h,-1,1); fur=np.clip((.30-L)*4,0,1); c=np.array([128,120,108])/255*(.55+.62*L)[...,None]*(1+.06*noise(.4,40,500,95)[...,None]); c=c*(1-.55*fur[...,None]); li=np.clip((noise(1.1,3,120,96)-1.1)*1.6,0,1)[...,None]*(L[...,None]>.5); c=c*(1-li*.35)+np.array([134,142,124])/255*li*.35
    plate=np.clip((noise(1.0,8,200,97,ax=.5)-1)*1.2,0,1)[...,None]; c*=1+.12*plate; save('bark',c,fromheight(cv2.GaussianBlur(h.astype(np.float32),(0,0),.9),2.4),.5+.1*fur,80,82,512)
@job
def stucco():   # painted render, 3 m
    a=flat(photo('plaster003'),100,1); b=flat(photo('plaster005'),200,.5); L=lum(tone(a,(200,200,200),0,1.3)); s=lum(tone(b,(200,200,200),0,1.0)); c=.80*(L/L.mean())*(1+(s/s.mean()-1)*.6)*np.array([1,.992,.97]); cr=abs(noise(1.25,2,120,101)); ck=np.clip(1-cr/.010,0,1)*(noise(1,1,4,102)>.6); c*=(1-.35*ck)[...,None]
    save('stucco',c,addn(photon('plaster003'),fromheight(-ck*.8,.8)),rough(c,.3),80,82,512,k=1.3)
@job
def block():   # painted or bare 40 x 20 cm concrete block, 2.4 m
    d,r,c,fx,fy=cells(6,12,.5,.7,111); a=flat(photo('concrete012'),90,.9); f=flat(photo('asphalt015'),50,1); a=lum(tone(a,(160,160,160),0,1.6)); f=lum(tone(f,(160,160,160),0,.55)); v=np.random.default_rng(5).random((12,6)); m=pick(a*f/f.mean(),r,c,6); m=m*(1+.13*(v[r,c]-.5))[...,None]*np.array([1,.985,.95])
    j=np.clip(1-(d-2.2)/2.2,0,1); c0=m*(1-j[...,None])+.52*f/f.mean()*np.array([1,.98,.94])*j[...,None]; c0*=(1-.10*np.clip(1-d/14,0,1))[...,None]; n=photon('asphalt015')*np.array([.55,.55,1]); save('block',c0,addn(n,fromheight(cv2.GaussianBlur((-j*1.7).astype(np.float32),(0,0),1.0),1.0)),.5+.05*j,80,80,512)
@job
def metalroof():   # standing seam sheet, 2 seams per metre, faded paint
    a=lum(tone(flat(photo('corrugatedsteel005'),200,.4),(196,196,196),0,.9)); x=(X%(N/2))-24; s=np.exp(-(x/7)**2); sh=np.clip(1-abs(x-15)/12,0,1); c=a*np.array([1,1,.985])*(1-.30*sh*0-.22*np.exp(-((x-12)/5)**2)+.10*s)[...,None]; st=np.clip(noise(1.0,3,200,121,ax=1,ay=.05)*.5,-1,1); c*=(1+.045*st)[...,None]
    ru=np.clip((noise(1.05,4,240,122,ay=.35)-2.2)*2.5,0,1)[...,None]; c=c*(1-ru*.7)+tone(photo('rust003'),(122,78,56),.8,1)*ru*.7; oil=noise(1.8,1,5,123); save('metalroof',c,fromheight((s*5+oil*2.2).astype(np.float32),.55),np.clip(.5+.05*st+.25*ru[...,0],0,1),80,82,512)
@job
def rust(): c=tone(flat(photo('rust003'),200,.4),(112,76,58),.62,1.25); save('rust',c,photon('rust003'),rough(c,.5),78,78,512)
@job
def membrane():   # rolled flat roofing with lapped seams, ponding marks, 4 m
    a=lum(tone(flat(photo('asphalt004'),80,1),(150,150,150),0,1)); b=lum(tone(flat(photo('concrete036'),160,.8),(150,150,150),0,.5)); c=a*(b/b.mean())*np.array([1,.99,.965]); y=(Y+3*noise(1,1,12,131))%(N/4); lap=np.exp(-((y-10)/3)**2); bl=np.clip(1-abs(y-22)/16,0,1)*np.clip(.5+.5*noise(1,3,60,132),0,1)
    p=noise(1.5,1,14,133); ring=np.exp(-((p-1.1)/.12)**2); c=c*(1-.45*lap-.22*bl-.12*np.clip(p-1.1,0,1)-.10*ring)[...,None]; save('membrane',c,addn(photon('asphalt004')*np.array([.6,.6,1]),fromheight((np.clip((y-10)/3,0,1)*(y<128)*1.2).astype(np.float32),.6)),.5+.0*p,78,78,512)
@job
def glassbrick():   # 20 cm glass blocks
    d,r,c,fx,fy=cells(5,5,0,.4,141); v=np.random.default_rng(9).random((5,5))[r,c]; rx=np.hypot(fx-.5,fy-.5); rip=np.sin(fx*26+3*np.sin(fy*7+v*9))*.5+np.sin(fy*22+v*20)*.5; g=.46+.05*rip+.10*(v-.5)-.10*rx; j=np.clip(1-(d-7)/3,0,1); cc=np.dstack([g*.92,g*1.0,g*.97]); cc=cc*(1-j[...,None])+np.array([.60,.59,.56])*j[...,None]*(1+.05*noise(.5,20,300,142)[...,None])
    save('glassbrick',cc,fromheight(cv2.GaussianBlur((np.clip(d/26,0,1)*7+rip*1.6*(1-j)).astype(np.float32),(0,0),1.2),.35),.12+.8*j,80,82,512)
@job
def water_n():
    n=512; w=noise(1.7,2,64,101,n)+.35*noise(1.4,16,120,102,n); cv2.imwrite(f'{OUT}/water_n.webp',((fromheight(w,2.2)*.5+.5)*255).astype(np.uint8)[:,:,::-1],[cv2.IMWRITE_WEBP_QUALITY,88])
@job
def macro():   # R broad blotches, G medium mottling, B vertical water streaks (from a leak photo). Read by every surface shader.
    n=512; s=lambda a:np.clip(a*.20+.5,0,1); a=raw('leaking002','color')[...,:3].astype(np.float32).mean(2); b=raw('leaking003','color')[...,2].astype(np.float32); L=cv2.resize(a/a.max()+b/b.max()*.6,(n,n),interpolation=cv2.INTER_AREA); L=L/np.maximum(wide(L,60)[...,0],1e-3)
    w=.5-.5*np.cos(np.arange(n)/n*2*np.pi); L=L*w[:,None]+np.roll(L,n//2,0)*(1-w[:,None]); L=(L-L.mean())/L.std(); cv2.imwrite(f'{OUT}/macro.webp',(np.dstack([s(noise(1.35,1,90,151,n)),s(noise(1.0,4,220,152,n)),np.clip(L*.18+.42,0,1)])*255).astype(np.uint8)[:,:,::-1],[cv2.IMWRITE_WEBP_QUALITY,92])
@job
def clouds():   # R cloud mass, G edge detail, B stratus sheet, tileable
    n=1024; s=lambda a,k=.20:np.clip(a*k+.5,0,1)
    def worley(m,seed):
        g=np.random.default_rng(seed); p=g.random((m,m,2)); y,x=np.mgrid[0:n,0:n]/n*m; o=np.full((n,n),9.)
        for i in (-1,0,1):
            for j in (-1,0,1):
                cy=np.floor(y).astype(int)+i; cx=np.floor(x).astype(int)+j; q=p[cy%m,cx%m]; o=np.minimum(o,np.hypot(x-cx-q[...,0],y-cy-q[...,1]))
        return 1-o
    bill=worley(7,1)+.5*worley(15,2)+.25*worley(31,3)+.12*worley(63,4); bill=(bill-bill.mean())/bill.std(); m=noise(1.5,1,60,161,n); r=.62*m+.55*bill; r/=r.std(); g=.5*worley(23,5)+.35*worley(47,6)+.2*worley(95,7); g=(g-g.mean())/g.std(); st=noise(1.55,1,200,162,n,ax=1,ay=1.7)
    cv2.imwrite(f'{OUT}/clouds.webp',(np.dstack([s(r),s(g),s(st)])*255).astype(np.uint8)[:,:,::-1],[cv2.IMWRITE_WEBP_QUALITY,90])
# ---------- decals: 4 x 4 cells, names in src/materials.js DECALS ----------
@job
def decal():
    S=512; At=np.zeros((S*4,S*4,4),np.float32); y,x=np.mgrid[0:S,0:S].astype(np.float32); u=x/S-.5; v=y/S-.5; r=np.hypot(u,v); nz=lambda b,lo,hi,s,**k:noise(b,lo,hi,s,S,**k); edge=np.clip((.5-np.maximum(abs(u),abs(v)))*14,0,1); sm=lambda a,b,t:np.clip((t-a)/(b-a),0,1)**2*(3-2*np.clip((t-a)/(b-a),0,1)); up=1-y/S
    ph=lambda n:cv2.resize(photo(n),(S,S),interpolation=cv2.INTER_AREA)
    def put(i,rgb,a): c,q=i%4,i//4; rgb=np.broadcast_to(np.asarray(rgb,np.float32),(S,S,3)); At[q*S:q*S+S,c*S:c*S+S]=np.dstack([rgb,np.clip(a,0,1)*edge])
    b1=nz(1.3,2,60,201); put(0,[.055,.05,.048],sm(.42,.05,r+.05*b1)*(.55+.25*nz(1,3,80,202))+.5*sm(.9,1.6,nz(1.1,8,120,203))*(r<.45))           # oil
    put(1,[.13,.115,.095],sm(.48,.08,r+.09*b1)*np.clip(.34+.16*nz(1.1,3,120,204),0,.6))                                                        # stain
    L=cv2.resize(raw('leaking002','color')[...,:3].astype(np.float32).mean(2),(S,S),interpolation=cv2.INTER_AREA); L=np.clip((L/np.percentile(L,97)),0,1.2); L2=np.clip(L-.32,0,1)*1.5; side=sm(.5,.30,abs(u)+.05*nz(1,3,30,205,ay=.1)); fall=sm(0,.75,up+.18*nz(1,3,40,206,ay=.05)); src=np.clip(.35+up*.9,0,1)
    put(2,tone(ph('rust005'),(128,70,40),.8,1),L2*side*fall*src*1.15); put(3,[.10,.095,.085],L2*side*fall*src*.95)                             # rust run, water run
    def walk(seed,n=1,w=2.2,wob=1.0,br=.25,vert=True):
        g=np.random.default_rng(seed); im=np.zeros((S,S),np.uint8)
        def go(px,py,a,L,w):
            pts=[(px,py)]
            for _ in range(int(L/7)): a+=g.normal(0,.30*wob); a*=.94 if vert else 1; px+=math.sin(a)*7; py+=math.cos(a)*7; pts.append((px,py)); (g.random()<br*.12 and w>.9) and go(px,py,a+g.choice([-1,1])*g.uniform(.5,1.2),L*.3,w*.6)
            for p,q in zip(pts,pts[1:]): cv2.line(im,tuple(int(k*8) for k in p),tuple(int(k*8) for k in q),255,max(1,int(round(w*g.uniform(.5,1.4)))),cv2.LINE_AA,3)
        for k in range(n): go(S*(.5 if n==1 else g.uniform(.2,.8)),6,0,S*1.0,w)
        return im.astype(np.float32)/255
    ck=walk(5,1,2.6,1.1,.6); halo=cv2.GaussianBlur(ck,(0,0),5); put(4,[.07,.066,.06],ck*.88+halo*.35)                                           # crack
    P=np.random.default_rng(6).random((90,2))*S; dd=np.sort(np.stack([np.hypot(x+5*nz(1,4,60,207)-a,y+5*nz(1,4,60,208)-b) for a,b in P]),0)[:2]; web=np.clip(1-(dd[1]-dd[0])/2.6,0,1); put(5,[.07,.066,.06],(web*.85+cv2.GaussianBlur(web,(0,0),5)*.4)*sm(.5,.30,r+.08*b1)) # alligator cracking
    ts=cv2.GaussianBlur(walk(9,1,17,.55,.10),(0,0),1.6); put(6,np.array([.048,.047,.047])*(1+.12*nz(.5,20,200,209)[...,None]),sm(.25,.6,ts+.05*nz(.8,10,120,210))*.96)   # tar sealed crack
    bx=np.maximum(abs(u+.006*nz(1,2,30,211)),abs(v+.006*nz(1,2,30,212))); put(7,tone(ph('asphalt015'),(66,65,65),.3,.9)*(1-.45*np.exp(-((bx-.455)/.008)**2))[...,None],sm(.468,.462,bx))   # newer asphalt patch
    lv=cv2.resize(raw('scatteredleaves007','color')[...,:3].astype(np.float32)/255,(S,S),interpolation=cv2.INTER_AREA); al=sm(.05,.12,np.abs(lv-np.array([.5,.5,.5])).max(2)); keep=sm(-.1,.5,nz(1.2,2,20,213)+.8-r*2.4); put(8,tone(lv,(112,84,60),.62,1.05),al*sm(.35,.6,keep))      # fallen leaves
    gg=tone(ph('grass004'),(86,94,52),.62,1.3); ln=np.exp(-(u*9+.35*nz(1,2,14,214))**2); wl=ln*.9+.35*sm(.34,.1,r); put(9,gg,sm(.52,.72,wl*(.62+.30*nz(.9,6,120,215))+.16*nz(.3,60,240,216)*wl))   # weeds along a seam
    put(10,tone(ph('ground047'),(74,82,48),.7,1.1),sm(.45,.75,(.75-r*1.1)+.22*nz(1.0,4,140,217)))                                                # moss
    gm=np.zeros((S,S),np.float32); g=np.random.default_rng(8)
    for _ in range(46): cv2.ellipse(gm,(int(g.uniform(30,S-30)),int(g.uniform(30,S-30))),(int(g.uniform(3,7)),int(g.uniform(3,6))),g.uniform(0,180),0,360,float(g.uniform(.45,.85)),-1,cv2.LINE_AA)
    put(11,[.15,.145,.14],gm)                                                                                                                     # old gum
    pp=np.zeros((S,S),np.float32); pc=np.zeros((S,S,3),np.float32)
    for k in range(5):
        cx,cy=g.uniform(.25,.75,2)*S; w,h=g.uniform(60,105),g.uniform(80,135); a=g.normal(0,.08); X1=(x-cx)*math.cos(a)+(y-cy)*math.sin(a); Y1=-(x-cx)*math.sin(a)+(y-cy)*math.cos(a); t=np.maximum(abs(X1)/w,abs(Y1)/h)+.16*nz(1.1,2,60,220+k); m=sm(1.0,.97,t); tn=g.uniform(.66,.82); line=1-.30*((Y1%17<5)&(abs(X1)<w*.74)&(abs(Y1)<h*.6)&(nz(.6,8,60,230+k)>-.6)); q=np.array([tn,tn*.98,tn*.92])*line[...,None]*(1+.05*nz(1,3,60,240+k)[...,None]); pc=pc*(1-m[...,None])+q*m[...,None]; pp=np.maximum(pp,m)
    put(12,pc,pp*.93)                                                                                                                             # torn, sun-bleached notices, no readable words
    put(13,[.80,.80,.79],sm(.5,.25,r+.06*b1)*np.clip(.26+.22*nz(1.1,3,160,250),0,.7))                                                             # road salt residue
    tk=np.exp(-((abs(u+.02*np.sin(v*4))-.27)/.055)**2); put(14,[.05,.05,.05],tk*np.clip(.5+.18*nz(.9,6,140,251,ay=.15),0,.8)*sm(.5,.38,abs(v)))    # tyre marks along v
    pn=nz(1.05,3,200,252)+.6*nz(1,1,4,253)-1.2*r; pm=sm(.55,.62,pn); rim=np.exp(-((pn-.55)/.05)**2); put(15,tone(ph('planks004'),(116,106,94),.5,1.1)*(1-.45*rim)[...,None],np.maximum(pm*.95,rim*.5))   # peeled paint, bare board below
    for i in range(16):                                                                                                                           # spread colour under clear pixels so edges stay clean when small
        c,q=i%4,i//4; A=At[q*S:q*S+S,c*S:c*S+S]; w=A[...,3:]+1e-4; bl=cv2.GaussianBlur(A[...,:3]*w,(0,0),14)/np.maximum(cv2.GaussianBlur(w,(0,0),14)[...,None] if cv2.GaussianBlur(w,(0,0),14).ndim==2 else cv2.GaussianBlur(w,(0,0),14),1e-5); A[...,:3]=np.where(A[...,3:]<.05,bl,A[...,:3])
    cv2.imwrite(f'{OUT}/decal.webp',(np.clip(At,0,1)*255).astype(np.uint8)[:,:,[2,1,0,3]],[cv2.IMWRITE_WEBP_QUALITY,76])
# ---------- leaf cards: photographed leaves pasted along drawn twigs. Neutral tone, the season colour comes from the shader ----------
def leaves(name,srcs,cnt,seed,size):
    S=1024; r=np.random.default_rng(seed); im=np.zeros((S,S,4),np.float32); bank=[]
    for s in srcs:
        try: a=raw(s,'color',1); a=a if a[...,3].min()<20 else raw(s,'color',0)
        except IndexError: a=raw(s,'color',0)
        rgb=a[...,:3].astype(np.float32)/255; al=(a[...,3]>110).astype(np.uint8) if a[...,3].min()<20 else (np.abs(rgb-rgb[4,4]).max(2)>.09).astype(np.uint8); al=cv2.morphologyEx(al,cv2.MORPH_OPEN,np.ones((5,5),np.uint8)); n,lab,st,_=cv2.connectedComponentsWithStats(al)
        for i in range(1,n):
            x,y,w,h,ar=st[i]
            if ar<9000: continue
            m=(lab[y:y+h,x:x+w]==i).astype(np.float32); c=rgb[y:y+h,x:x+w]; L=lum(lin(c))[...,0]; L=L/max((L*m).sum()/m.sum(),1e-4); bank.append((L,m))
    tw=[]
    def twig(x,y,a,L,w,dep):
        for i in range(int(L/12)):
            a+=r.normal(0,.10); X1=x+math.cos(a)*12; Y1=y+math.sin(a)*12; cv2.line(im,(int(x),int(y)),(int(X1),int(Y1)),(.36,.31,.25,1),max(1,int(w)),cv2.LINE_AA); x,y=X1,Y1; w*=.97; tw.append((x,y,a)) if dep>0 or i>3 else None
            if dep<2 and r.random()<.24: twig(x,y,a+r.choice([-1,1])*r.uniform(.4,.9),L*.5,w*.6,dep+1)
    for i in range(6): twig(S/2,S/2,i/6*6.283+r.normal(0,.25),S*.40,7,0)
    for k in range(cnt):
        x,y,a=tw[r.integers(len(tw))]; L,m=bank[r.integers(len(bank))]; s=size*r.uniform(.7,1.2)/max(L.shape); fw=r.uniform(.45,1); M=cv2.getRotationMatrix2D((L.shape[1]/2,L.shape[0]/2),r.uniform(0,360),s); M=np.array([[fw,0,0],[0,1,0]])@np.vstack([M,[0,0,1]]); M[:,2]+=[x+r.normal(0,14)-L.shape[1]/2*fw,y+r.normal(0,14)-L.shape[0]/2]
        A=cv2.warpAffine(m,M,(S,S),flags=cv2.INTER_AREA); l=cv2.warpAffine(L,M,(S,S),flags=cv2.INTER_AREA); g=r.uniform(.62,1.08); h=r.uniform(-.04,.04); c=np.dstack([l*(.66+h),l*.72,l*(.52-h)])*g; im[...,:3]=im[...,:3]*(1-A[...,None])+c*A[...,None]; im[...,3]=np.maximum(im[...,3],A)
    e=np.hypot(X-S/2,Y-S/2); im[...,3]*=(e<S*.495); w=im[...,3:]+1e-4; b=cv2.GaussianBlur(im[...,:3]*w,(0,0),12)/cv2.GaussianBlur(w,(0,0),12)[...,None]; im[...,:3]=np.where(im[...,3:]<.3,b,im[...,:3])
    print(name,'cover',round(float((im[...,3]>.42).mean()),3)); cv2.imwrite(f'{OUT}/{name}.webp',(np.clip(cv2.resize(im,(768,768),interpolation=cv2.INTER_AREA),0,1)*255).astype(np.uint8)[:,:,[2,1,0,3]],[cv2.IMWRITE_WEBP_QUALITY,78])
@job
def leaf_oval(): leaves('leaf_oval',['leafset003','leafset011'],420,3,92)
@job
def leaf_maple(): leaves('leaf_maple',MAPLE,300,4,120)
@job
def leaf_spruce(): leaves('leaf_spruce',['leafset019'],60,5,330)
MAPLE=['leafset010']
if __name__=='__main__':
    for k,f in JOB.items():
        if not ONLY or k in ONLY: f(); print(k,[os.path.getsize(f'{OUT}/{p}.webp')//1024 for p in (k,k+'_n') if os.path.exists(f'{OUT}/{p}.webp')],'KB',flush=True)
    print(round(sum(os.path.getsize(f'{OUT}/{f}') for f in os.listdir(OUT))/1e6,2),'MB')
