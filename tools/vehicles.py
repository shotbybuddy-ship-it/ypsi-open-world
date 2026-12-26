# Vehicles for assets/vehicles.glb: cars, box truck, bus, trains, bike, scooter, kayak, rail crossing gear.
# x = right, y = forward, z = up, metres, origin on the ground at the middle of the vehicle. Object names "name|material"; "nameL" = far version.
# Car bodies are a control cage of cross sections, subdivided, with the wheel arches cut by a boolean. Gaps, lamps and trim are draped on the finished skin.
import sys, math, os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from geo import *; from mathutils import Vector; from mathutils.bvhtree import BVHTree
import bmesh
reset(); OUT=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'assets','vehicles.glb'); ONLY=set(filter(None,os.environ.get('V','').split(',')))
BLK=(.022,.022,.024); RUB=(.045,.045,.047); GRY=(.30,.31,.32); CHR=(.46,.47,.48); ALU=(.40,.41,.42); OSW=bpy.data.fonts.load(os.path.join(os.path.dirname(os.path.abspath(__file__)),'fonts','oswald.ttf'))
def emit(name,mat,V,N,F,C,UV=None):
    "triangles with given corner normals: V verts, N per-vertex normals (already split where needed)"
    V=np.asarray(V,float); F=np.asarray(F,int)
    if not len(F): return
    me=bpy.data.meshes.new(f'{name}|{mat}'); me.from_pydata(V.tolist(),[],F.tolist()); L=me.loops; vi=np.empty(len(L),int); L.foreach_get('vertex_index',vi)
    if UV is None: UV=np.c_[V[:,1],V[:,2]+V[:,0]*.3]
    uv=me.uv_layers.new(name='UVMap'); uv.data.foreach_set('uv',np.asarray(UV,np.float32)[vi].ravel()); ca=me.color_attributes.new('Color','FLOAT_COLOR','POINT'); c=np.ones((len(V),4),np.float32); c[:,:3]=C; ca.data.foreach_set('color',c.ravel()); me.color_attributes.active_color=ca
    me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); n=np.asarray(N,float); n/=np.linalg.norm(n,axis=1)[:,None]+1e-9; me.normals_split_custom_set_from_vertices(n.tolist()); M=bpy.data.materials.get(mat) or bpy.data.materials.new(mat); me.materials.append(M)
    o=bpy.data.objects.new(f'{name}|{mat}',me); bpy.context.collection.objects.link(o)
def evalmesh(verts,faces,crease,level,cutters=(),mats=None,dec=0):
    "subdivide, then cut. returns verts, normals of the uncut skin, triangles, material index"
    me=bpy.data.meshes.new('t'); me.from_pydata(verts,[],faces); bm=bmesh.new(); bm.from_mesh(me); cl=bm.edges.layers.float.get('crease_edge') or bm.edges.layers.float.new('crease_edge')
    for e in bm.edges:
        k=tuple(sorted(v.index for v in e.verts)); e[cl]=crease.get(k,0)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(me); bm.free()
    for _ in range(8): me.materials.append(None)
    me.polygons.foreach_set('material_index',mats)
    o=bpy.data.objects.new('t',me); bpy.context.collection.objects.link(o); m=o.modifiers.new('s','SUBSURF'); m.levels=level; m.subdivision_type='CATMULL_CLARK'; m.boundary_smooth='PRESERVE_CORNERS'
    if dec: q=o.modifiers.new('d','DECIMATE'); q.ratio=dec; q.use_symmetry=True; q.symmetry_axis='X'
    def grab():
        d=bpy.context.evaluated_depsgraph_get(); d.update(); e=o.evaluated_get(d).to_mesh(); e.calc_loop_triangles(); V=np.array([v.co[:] for v in e.vertices]); T=np.array([t.vertices[:] for t in e.loop_triangles]); mi=np.array([t.material_index for t in e.loop_triangles]); N=np.array([v.normal[:] for v in e.vertices]); return V,N,T,mi
    skin=grab(); cut=skin
    if cutters:
        cs=[]
        for (cx,cy,cz,r,x0,x1) in cutters:
            n=26; vs=[(x,cy+r*math.cos(2*math.pi*i/n),cz+r*math.sin(2*math.pi*i/n)) for x in(x0,x1) for i in range(n)]; fs=[list(range(n)),list(range(2*n-1,n-1,-1))]+[[i,(i+1)%n,n+(i+1)%n,n+i][::-1] for i in range(n)]
            cm=bpy.data.meshes.new('c'); cm.from_pydata(vs,[],fs); b=bmesh.new(); b.from_mesh(cm); bmesh.ops.recalc_face_normals(b,faces=b.faces); b.to_mesh(cm); b.free(); co=bpy.data.objects.new('c',cm); bpy.context.collection.objects.link(co); cs.append(co); q=o.modifiers.new('b','BOOLEAN'); q.operation='DIFFERENCE'; q.object=co; q.solver='EXACT'
        cut=grab(); [bpy.data.objects.remove(c) for c in cs]
    bpy.data.objects.remove(o); return skin,cut
class Skin:
    "the finished body surface, to drape things on"
    def __init__(s,V,N,T): s.V,s.N,s.T=V,N,T; s.t=BVHTree.FromPolygons(V.tolist(),T.tolist())
    def n(s,p,i):
        a,b,c=(Vector(s.V[k]) for k in s.T[i]); p=Vector(p); v0,v1,v2=b-a,c-a,p-a; d00,d01,d11,d20,d21=v0@v0 if 0 else v0.dot(v0),v0.dot(v1),v1.dot(v1),v2.dot(v0),v2.dot(v1); q=d00*d11-d01*d01 or 1e-12; v=(d11*d20-d01*d21)/q; w=(d00*d21-d01*d20)/q; n=(1-v-w)*s.N[s.T[i][0]]+v*s.N[s.T[i][1]]+w*s.N[s.T[i][2]]; return n/(np.linalg.norm(n)+1e-9)
    def near(s,p): q,_,i,_=s.t.find_nearest(Vector(p)); return np.array(q),s.n(q,i)
    def ray(s,p,d):
        h=s.t.ray_cast(Vector(p),Vector(d).normalized())
        if h[0] is None: return s.near(p)
        return np.array(h[0]),s.n(h[0],h[2])
def side(sk,sx,y,z): return sk.ray((sx*2,y,z),(-sx,0,0))
def front(sk,sy,x,z): return sk.ray((x,sy*30,z),(0,-sy,0))
def top(sk,x,y): return sk.ray((x,y,4),(0,0,-1))
class Car:
    def __init__(s,name): s.name=name; s.g=G(); s.P=[]
    def ribbon(s,mat,pts,w,col,off=.004,closed=False):
        "pts = [(p,n)]: a thin strip lying on the skin"
        p=np.array([a for a,_ in pts]); n=np.array([b for _,b in pts]); q=np.r_[p,p[:1]] if closed else p; t=np.gradient(q,axis=0)[:len(p)]
        if closed: t=np.roll(p,-1,0)-np.roll(p,1,0)
        t/=np.linalg.norm(t,axis=1)[:,None]+1e-9; u=np.cross(n,t); u/=np.linalg.norm(u,axis=1)[:,None]+1e-9; w=np.broadcast_to(w,(len(p),))[:,None]; a=p+n*off-u*w/2; b=p+n*off+u*w/2; k=len(p); V=np.r_[a,b]; F=[]
        for i in range(k if closed else k-1): j=(i+1)%k; F+=[[i,k+j,k+i],[i,j,k+j]]
        F=np.array(F); f=np.cross(V[F[0][1]]-V[F[0][0]],V[F[0][2]]-V[F[0][0]]); F=F if f@n[0]>0 else F[:,::-1]; s.P.append((mat,V,np.r_[n,n],F,np.tile(col,(2*k,1))))
    def patch(s,mat,grid,col,off=.004,edge=None):
        "grid of (p,n): a lamp lens, grille or plate that follows the skin. edge = darker rim colour"
        n=len(grid); m=len(grid[0]); V=np.array([[a+b*off for a,b in r] for r in grid]).reshape(-1,3); N=np.array([[b for _,b in r] for r in grid]).reshape(-1,3); F=[]
        for i in range(n-1):
            for j in range(m-1): a=i*m+j; F+=[[a,a+1,a+m+1],[a,a+m+1,a+m]]
        F=np.array(F); f=np.cross(V[F[0][1]]-V[F[0][0]],V[F[0][2]]-V[F[0][0]]); F=F if f@N[F[0][0]]>0 else F[:,::-1]; C=np.tile(np.asarray(col,float),(len(V),1)) if np.ndim(col)==1 else np.asarray(col).reshape(-1,3)
        if edge is not None:
            for i in range(n):
                for j in range(m):
                    if i in(0,n-1) or j in(0,m-1): C[i*m+j]=edge
        s.P.append((mat,V,N,F,C))
    def flush(s,dy=0):
        if dy:
            s.P=[(a,b+np.array([0,dy,0]),c,d,e) for a,b,c,d,e in s.P]
            for m in s.g.m.values(): m['v']=[(x,y+dy,z) for x,y,z in m['v']]
        for mat in {p[0] for p in s.P}:
            V=[];N=[];F=[];C=[];k=0
            for q in s.P:
                if q[0]==mat: V.append(q[1]);N.append(q[2]);F.append(q[3]+k);C.append(q[4]);k+=len(q[1])
            emit(s.name,mat,np.concatenate(V),np.concatenate(N),np.concatenate(F),np.concatenate(C))
        s.g.objects(s.name)
LS=lambda a,b,n:np.linspace(a,b,n)
def quadgrid(fn,c,n,m):
    "bilinear grid over four corners c=(a,b,d,e) in 2D (a-b lower edge, e-d upper), each point draped by fn"
    a,b,d,e=(np.array(q,float) for q in c); return [[fn(*((a*(1-u)+b*u)*(1-v)+(e*(1-u)+d*u)*v)) for u in LS(0,1,m)] for v in LS(0,1,n)]
def build_car(name,L,W,sill,belt,roof,hood,deck,cab,ends,wheels,r,opt):
    """cab: dict yc cowl, yh header, stations [(ylow,yup,kind of the face that follows)], yr roof end, yd base of the rear glass
    hood/deck: heights at the nose/tail; ends: (front rounding, rear rounding)"""
    o=dict(xr=.70,crown=.035,tuck=.90,black=False,bedtop=None,nose=.10,tail=.08,hw=.80); o.update(opt); h=W/2; yf,yb=L/2,-L/2
    def low(y,tap,z4,x4=.925,zs=None):
        zz=sill+(z4-sill)*np.array([0,.17,.46,.79,1]) if zs is None else zs; xx=np.array([o['tuck'],.972,1,.988,x4])*h*tap; return [(xx[i],y,zz[i]) for i in range(5)]
    S=[]; tag=[]  # stations rear to front, tag = material of side-glass face (j=4) and top faces (j=5,6) between this and the next
    bz=lambda y:np.interp(y,[yb,cab['yd'],cab['yc'],yf],[belt+o.get('brise',.03),belt+o.get('brise',.03),belt,belt-.03])
    def hoodst(y,tap,z,dz=0,yo=(0,0,0)): return low(y,tap,z)+[(o['hw']*h*tap,y+yo[0],z+.018+dz),(.42*h*tap,y+yo[1],z+.018+o['crown']*.75+dz),(0,y+yo[2],z+.018+o['crown']+dz)]
    def cabst(yl,yu,z=None,zr=None,bow=0,x=None):
        x=o['xr'] if x is None else x; zr=roof if zr is None else zr; return low(yl,1,bz(yl))+[(x*h,yu,zr-.075),(x*h*.60,yu+bow*.7,zr-.012),(0,yu+bow,zr)]
    # tail
    if cab['yd']-yb>.42: # notchback or bed: a deck behind the glass
        S+=[hoodst(yb+.13,.945,deck-.045,0,(-.03,-.05,-.06)),hoodst(yb+.34,.985,deck,0,(-.02,-.03,-.03))]; tag+=['p','p']
        m=(cab['yd']+yb+.34)/2; S.append(hoodst(m,1,(deck+bz(cab['yd']))/2+.004)); tag.append('p')
        zd=bz(cab['yd']); S.append(low(cab['yd']+.06,1,zd)+[(.80*h,cab['yd']+.02,zd+.018),(.45*h,cab['yd']-.07,zd+.034),(0,cab['yd']-.10,zd+.038)]); tag.append('r')
    else:
        zd=bz(yb); S.append(low(yb+.15,.955,zd,.93)+[(.80*h,yb+.09,zd+.02),(.44*h,yb+.045,zd+.02),(0,yb+.03,zd+.02)]); tag.append('r')
    n0=len(S); st=cab['st']
    S.append(cabst(cab['ycr'],cab['yr'],zr=roof-o.get('rdrop',.03),bow=-.05,x=o['xr']*o.get('rtap',.97))); tag.append(cab.get('cp','p'))
    for a,b,k in st: S.append(cabst(a,b)); tag.append(k)
    S.append(cabst(cab['yc']-.10,cab['yh'],zr=roof-.03,bow=.09)); tag.append('w')
    zc=bz(cab['yc']); S.append(low(cab['yc'],1,zc)+[(.865*h,cab['yc']+.02,zc+.012),(.46*h,cab['yc']+.13,zc+.03),(0,cab['yc']+.17,zc+.036)]); tag.append('p')
    y1=yf-o['nose']-.28
    for t in (.33,.72): y=cab['yc']+.12+(y1-cab['yc']-.12)*t; S.append(hoodst(y,1-.012*t,zc+(hood-zc)*(t**1.25)*.86)); tag.append('p')
    S.append(hoodst(y1,.965,hood+.004)); tag.append('p'); S.append(hoodst(yf-o['nose'],.90,hood-o.get('drop',.075),0,(.03,.05,.055)))
    # cage: full width = right half + mirrored left half
    n=len(S); m=8; verts=[]; idx={}
    def vid(k,p):
        if k not in idx: idx[k]=len(verts); verts.append(p)
        return idx[k]
    def pt(i,j,sx): x,y,z=S[i][j]; return vid(('s',i,j,sx if j<7 else 0),(x*sx,y,z))
    faces=[]; fm=[]; cr={}
    def crease(a,b,v): k=tuple(sorted((a,b))); cr[k]=max(cr.get(k,0),v)
    K=dict(p=0,w=1,g=1,b=2,r=1)
    for i in range(n-1):
        for sx in(1,-1):
            for j in range(m-1):
                f=[pt(i,j,sx),pt(i+1,j,sx),pt(i+1,j+1,sx),pt(i,j+1,sx)]; faces.append(f if sx>0 else f[::-1]); t=tag[i]; fm.append(K[t] if (j==4 and t in 'gb') or (j>4 and t in 'wr') else 0)
        for sx in(1,-1):
            crease(pt(i,3,sx),pt(i+1,3,sx),o.get('sh',.75)); crease(pt(i,4,sx),pt(i+1,4,sx),.75); crease(pt(i,0,sx),pt(i+1,0,sx),.6)
            if tag[i] in 'gbp' and n0<=i<n-6: crease(pt(i,5,sx),pt(i+1,5,sx),.35)
            if i>=n-5: crease(pt(i,5,sx),pt(i+1,5,sx),.4)
            if tag[i] in 'wr': crease(pt(i,5,sx),pt(i+1,5,sx),.55); [crease(pt(q,j,sx),pt(q,j+1,sx),.6) for q in(i,i+1) for j in(5,6)]
            if tag[i] in 'gb': [crease(pt(q,4,sx),pt(q,5,sx),.5) for q in(i,i+1)]
            crease(pt(i,1,sx),pt(i+1,1,sx),.25)
        # floor
        faces.append([pt(i,0,-1),pt(i+1,0,-1),pt(i+1,0,1),pt(i,0,1)]); fm.append(3)
    def cap(i,sy,bul): # nose or tail: grid between the side points and the top points
        Fz=[S[i][j][2] for j in range(4)]
        def q(l,k,sx):
            if l==4: return pt(i,4+k,sx)
            if k==0: return pt(i,l,sx)
            x=S[i][4+k][0]; x=x if k<3 else 0; f=1-(x/(h*.9))**2*.55; return vid(('c',i,l,k,sx if k<3 else 0),(x*sx*(1.0 if l else .97),S[i][l][1]+sy*bul[l]*f,Fz[l]))
        for sx in(1,-1):
            for l in range(4):
                for k in range(3): f=[q(l,k,sx),q(l,k+1,sx),q(l+1,k+1,sx),q(l+1,k,sx)]; faces.append(f if (sx>0)==(sy<0) else f[::-1]); fm.append(0)
        e=[q(0,k,1) for k in range(4)]+[q(0,k,-1) for k in(2,1,0)]
        for a,b in zip(e,e[1:]): crease(a,b,.6)
        for sx in(1,-1): crease(q(4,0,sx),q(4,1,sx),o.get('ce',.3)); crease(q(4,1,sx),q(4,2,sx),o.get('ce',.3)); crease(q(4,2,sx),q(4,3,sx),o.get('ce',.3))
        faces.append([pt(i,0,-1)]+e[4:6][::-1]+[e[3]]+e[1:3][::-1]+[pt(i,0,1)] if 0 else e); fm.append(3)
    nb,tb=o['nose'],o['tail']; cap(n-1,1,o.get('fb',(nb*.72,nb*1.0,nb*.96,nb*.70))); cap(0,-1,o.get('rb',(tb*.9,tb*1.35,tb*1.1,tb*.7)))
    sill2=sill; cuts=[]
    for sx in(1,-1):
        for y in wheels: cuts.append((0,y,r+.012,r+.062,min(sx*(h-.27),sx*(h+.3)),max(sx*(h-.27),sx*(h+.3))))
    (V,N,T,mi),(Vc,_,Tc,mc)=evalmesh(verts,faces,cr,2,cuts,fm); c=Car(name); sk=c.sk=Skin(V,N,T); c.h=h; c.d=dict(L=L,W=W,sill=sill,belt=belt,roof=roof,hood=hood,deck=deck,yf=yf,yb=yb,bz=bz,wheels=wheels,r=r,cab=cab)
    # sort the cut mesh into paint, glass, black
    cen=Vc[Tc].mean(1); fn=np.cross(Vc[Tc[:,1]]-Vc[Tc[:,0]],Vc[Tc[:,2]]-Vc[Tc[:,0]]); fn/=np.linalg.norm(fn,axis=1)[:,None]+1e-12
    B={k:([],[],[],[]) for k in('paint','carglass','black')}
    for f,t in enumerate(Tc):
        p=cen[f]; q,_,ti,dist=sk.t.find_nearest(Vector(p)); liner=any(abs(math.hypot(p[1]-y,p[2]-r-.012)-(r+.062))<.012 and abs(p[0])>h-.275 or (abs(abs(p[0])-(h-.27))<.004 and math.hypot(p[1]-y,p[2]-r-.012)<r+.07) for y in wheels) and dist>1e-4
        k='black' if liner or mi[ti] in(2,3) else 'carglass' if mi[ti]==1 else 'paint'
        if o['bedtop'] and k=='paint' and p[1]<o['bedtop'] and p[1]>yb+.10 and p[2]>deck-.02 and abs(p[0])<h*.86: continue
        vv,nn,cc,ff=B[k]; a=len(vv)
        for i in t:
            P=Vc[i]; nr=fn[f] if liner else sk.near(P)[1]
            if not liner and nr@fn[f]<.3: nr=fn[f]
            vv.append(P); nn.append(nr); ao=1-.42*max(0,1-(P[2]-sill)/.22)*(k=='paint')
            for y in wheels: ao-=.25*max(0,1-abs(math.hypot(P[1]-y,P[2]-r)-r-.06)/.07)*(abs(P[0])>h*.9)
            cc.append((.012,.012,.013) if liner else BLK if k=='black' else (1,1,1) if k=='carglass' else (ao,)*3)
        ff.append((a,a+1,a+2))
    for k,(vv,nn,cc,ff) in B.items():
        if ff: c.P.append((k,np.array(vv),np.array(nn),np.array(ff),np.array(cc)))
    # inner shell so that you look into a cabin, not through the far door
    (Vi,Ni,Ti,mii),_=evalmesh(verts,faces,cr,1,(),fm); keep=[t for t,k in zip(Ti,mii) if k in(0,2) and cab['yd']-.05<Vi[t].mean(0)[1]<cab['yc']+.12 and Vi[t].mean(0)[2]>sill+.2]
    if keep: K_=np.array(keep)[:,::-1]; Vj=Vi-Ni*.035; c.P.append(('black',Vj,-Ni,K_,np.tile((.05,.05,.052),(len(Vj),1))))
    # the bonnet seen from the driver's seat, where most of it faces away
    hd=[t for t,k in zip(Ti,mii) if k==0 and Vi[t].mean(0)[1]>cab['yc']-.06 and Ni[t].mean(0)[2]>.6]
    if hd: c.P.append(('paint',Vi-Ni*.006,Ni,np.r_[np.array(hd)[:,::-1],np.array(hd)],np.ones((len(Vi),3))))
    c.cage=(verts,faces,cr,fm,cuts); return c
def interior(c,seats,wy,wz):
    d=c.d; h=c.h; g=c.g; f=d['sill']+.06; dk=(.055,.055,.058); y0,y1=d['cab']['yd'],d['cab']['yc']; g.box('black',-h*.86,y0,f-.03,h*.86,y1+.1,f,(.04,.04,.04))
    dash=[[(x,y,z) for y,z in((y1+.12,d['belt']-.02),(y1-.02,d['belt']+.01),(y1-.22,d['belt']-.05),(y1-.27,d['belt']-.16),(y1-.20,f+.25))] for x in LS(-h*.84,h*.84,4)]; [g.grid('black',dash,(.05,.05,.053),flip=q) for q in(True,False)]; g.box('black',-.16,y1-.50,f,.16,y1-.02,d['belt']-.30,(.045,.045,.047)); g.box('trim',-.36*h/.92-.15,y1-.285,d['belt']-.13,-.36*h/.92+.15,y1-.26,d['belt']-.04,(.02,.02,.022))
    for y,zb,xs in seats:
        for x,w in xs:
            g.push(x,y,0); s=[(-.02,.0,.0),(.0,.12,.0)]
            for (yy0,z0,yy1,z1,t) in((.02,zb,.44,zb+.13,.0),):
                g.box('black',-w/2,yy0,z0,w/2,yy1,z1,dk)
            g.grid('black',[[(xx,-.10-.12*t-.05*math.cos(xx/w*2.4),zb+.06+.60*t) for t in LS(0,1,4)] for xx in LS(-w/2,w/2,5)],dk); g.grid('black',[[(xx,-.02-.14*t+.03*abs(xx/w*2)**2,zb+.06+.60*t) for t in LS(0,1,4)] for xx in LS(-w/2,w/2,5)],dk,flip=True); g.box('black',-w/2,-.20,zb+.60,w/2,-.12,zb+.665,dk)
            for hx in ((0,) if w<.7 else (-w*.32,w*.32)): g.box('black',hx-.125,-.24,zb+.70,hx+.125,-.15,zb+.87,dk)
            g.pop()
    M=np.eye(4); a=.42; M[:3,:3]=[[1,0,0],[0,math.cos(a),math.sin(a)],[0,-math.sin(a),math.cos(a)]]; M[:3,3]=(-.36*h/.92,wy,wz); g.pushm(M@np.array([[1,0,0,0],[0,0,1,0],[0,1,0,0],[0,0,0,1.]])); g.tube('black',[(.18*math.cos(t),.18*math.sin(t),0) for t in LS(0,2*math.pi,15)],.014,5,BLK); g.box('black',-.17,-.02,-.01,.17,.03,.01,BLK); g.pop()
def wheel(name,style,r=.33,w=.21,seg=26):
    "axle along x, outer face at +x, hub plane at x=0 = middle of the tyre"
    g=G(); M=np.array([[0,0,1,0],[1,0,0,0],[0,1,0,0],[0,0,0,1.]]); g.pushm(M); hw=w/2; rr=r*.655
    g.lathe('tire',[(rr,hw*.80),(rr+.012,hw*.97),(r*.86,hw*1.0),(r*.955,hw*.88),(r*.995,hw*.62),(r,hw*.3),(r,-hw*.3),(r*.995,-hw*.62),(r*.955,-hw*.88),(rr,-hw*.9)],seg,(.05,.05,.052))
    for q in(-.45,0,.45): g.lathe('tire',[(r*1.0008,hw*q-.006),(r*1.0008,hw*q+.006)],seg,(.018,.018,.018))
    if style=='A':
        g.lathe('metal',[(rr*.80,-hw*.4),(rr*.93,hw*.45),(rr*.97,hw*.74),(rr*1.02,hw*.82),(rr*1.02,hw*.70)],seg,ALU); g.cyl('black',0,0,-hw*.5,rr*.82,hw*.55,16,(.03,.03,.03)); g.lathe('metal',[(rr*.62,hw*.12),(rr*.62,hw*.2),(.05,hw*.2)],14,(.20,.19,.18))
        for k in range(5):
            for q in(-1,1):
                a=k*2*math.pi/5+q*.17; b=k*2*math.pi/5+q*.24; u,v=np.array([math.cos(a),math.sin(a)]),np.array([-math.sin(a),math.cos(a)]); e=np.array([math.cos(b),math.sin(b)])
                P=[[(*(u*.055+v*t*.022),hw*z) for t,z in((-1,.42),(-.7,.62),(.7,.62),(1,.42))],[(*(e*rr*.6+v*t*.017),hw*z) for t,z in((-1,.4),(-.7,.60),(.7,.60),(1,.4))],[(*(e*rr*.95+v*t*.023),hw*z) for t,z in((-1,.45),(-.7,.66),(.7,.66),(1,.45))]]; g.grid('metal',P,ALU,flip=True)
        g.lathe('metal',[(.075,hw*.3),(.07,hw*.60),(.045,hw*.66)],12,ALU); g.lathe('black',[(.034,hw*.66),(.03,hw*.70),(0,hw*.71)],10,(.10,.10,.10)); [g.cyl('black',.052*math.cos(a),.052*math.sin(a),hw*.58,.008,.012,6,(.12,.12,.12)) for a in np.arange(5)*1.2566+.6]
    elif style=='B':
        n=18; g.lathe('metal',[(rr*1.02,hw*.70),(rr*1.02,hw*.84),(rr*.94,hw*.80),(rr*.86,hw*.70)],seg,(.34,.345,.35)); g.lathe('metal',[(rr*.52,hw*.66),(rr*.40,hw*.78),(rr*.2,hw*.80),(0,hw*.80)],14,(.34,.345,.35)); g.cyl('black',0,0,-hw*.2,rr*.9,hw*.7,16,(.025,.025,.025))
        for k in range(n): a=k*2*math.pi/n; b=a+2*math.pi/n*.62; g.poly('metal',[(rr*q*math.cos(t),rr*q*math.sin(t),hw*z) for q,t,z in((.88,a,.71),(.88,b,.71),(.50,b,.67),(.50,a,.67))],(.33,.335,.34))
    else:
        g.lathe('metal',[(rr*1.02,hw*.9),(rr*.96,hw*.95),(rr*.90,hw*.6),(rr*.84,hw*.1),(rr*.42,-hw*.05),(rr*.36,hw*.35),(rr*.30,hw*.55),(0,hw*.58)],seg,(.42,.42,.41)); [g.cyl('metal',rr*.62*math.cos(a),rr*.62*math.sin(a),hw*-.02,.017,.05,6,(.3,.27,.24)) for a in np.arange(10)*.6283]; [g.cyl('black',rr*.75*math.cos(a),rr*.75*math.sin(a),hw*-.0,.035,.02,8,BLK) for a in np.arange(5)*1.2566]
    g.pop(); g.objects(name); return r
# ---- finishing: everything draped on a body ------------------------------------------------------
def finish(c,o):
    d=c.d; sk=c.sk; h=c.h; g=c.g; b=d['bz']; yf,yb,sill=d['yf'],d['yb'],d['sill']; cab=d['cab']; wf,wr=d['wheels'][1],d['wheels'][0]; GAPC=(.012,.012,.013); r=d['r']; ws=[y for y in d['wheels'] if abs(y)<yf]
    vline=lambda sx,pts:[side(sk,sx,y,z) for y,z in pts]
    def seg2(P,k=7): return [tuple(np.array(P[i])*(1-t)+np.array(P[i+1])*t) for i in range(len(P)-1) for t in LS(0,1,k)[:-1]]+[P[-1]]
    st=cab['st']
    for sx in(1,-1):
        # doors: each is a line from the belt down to the sill
        for P in o['doors']: c.ribbon('black',vline(sx,seg2(P)),.007,GAPC)
        ys=[q[0] for P in o['doors'] for q in P]; c.ribbon('black',vline(sx,[(y,sill+.075) for y in LS(min(ys),max(ys),16)]),.007,GAPC)
        for (y,z) in o['handles']:
            c.patch('black',quadgrid(lambda a,e:side(sk,sx,a,e),((y-.095,z-.022),(y+.095,z-.022),(y+.095,z+.024),(y-.095,z+.024)),3,5),(.03,.03,.03),.002)
            p,q=side(sk,sx,y,z); hc=o.get('hcol'); g.push(p[0],p[1],p[2]); X=sorted((sx*.012,sx*.032)); g.box('black' if hc else 'paint',X[0],-.09,-.004,X[1],.085,.020,hc or (1,1,1)); g.pop()
        # rub strip / cladding
        if 'strip' in o: z,w,col=o['strip']; a0,a1=wr+r+.10,wf-r-.10; c.ribbon('black',vline(sx,[(y,z) for y in LS(a0,a1,18)]),w,col,.012)
        if o.get('clad'):
            for y in ws: c.ribbon('black',[side(sk,sx,y+(r+.085)*math.cos(a),max(sill+.01,r+.012+(r+.085)*math.sin(a))) for a in LS(-.42,math.pi+.42,26)],.06,o['clad'],.006)
            c.ribbon('black',vline(sx,[(y,sill+.07) for y in LS(wr+r+.05,wf-r-.05,14)]),.13,o['clad'],.007)
        else:
            for y in ws: c.ribbon('paint',[side(sk,sx,y+(r+.078)*math.cos(a),max(sill+.01,r+.012+(r+.078)*math.sin(a))) for a in LS(-.42,math.pi+.42,24)],.030,(.86,.86,.86),.005)
        # rubber round the side glass, following the belt line and roof rail, plus uprights
        gl=[(cab['ycr'],cab['yr'],cab.get('cp','p'))]+list(st)+[(cab['yc']-.10,cab['yh'],'e')]; tz=d['roof']-.095
        def sidept(yl,yu,t): return side(sk,sx,yl+(yu-yl)*t,b(yl)+.012+(tz-b(yl)-.012)*t)
        runs=[]; 
        for i,(yl,yu,k) in enumerate(gl[:-1]):
            if k in 'gb': runs.append(i)
        if runs:
            a,e=gl[runs[0]],gl[runs[-1]+1]; low=[sidept(y,y,0) for y in LS(a[0]+.03,e[0]-.02,18)]; c.ribbon('black',low,.026,o.get('sillc',RUB),.004)
            up=[side(sk,sx,y,d['roof']-.088-.02*max(0,(y-e[1]+.2)/.2 if y>e[1]-.2 else 0)) for y in LS(a[1]+.03,e[1]-.03,16)]; c.ribbon('black',up,.022,RUB,.004)
            c.ribbon('black',[sidept(a[0]+.02,a[1]+.03,t) for t in LS(0.02,.97,8)],.026,RUB,.004); c.ribbon('black',[sidept(e[0]-.0,e[1]-.02,t) for t in LS(0.02,.97,10)],.030,RUB,.004)
            for q in o.get('quarter',[]): c.ribbon('black',[sidept(q[0],q[1],t) for t in LS(0.02,.97,8)],.022,RUB,.005)
        # mirror
        my,mz=o['mirror']; p,_=side(sk,sx,my,mz-.06); g.push(p[0]+sx*.02,my,mz); mw,mh=o.get('ms',(.20,.135)); P=[]
        for yy,k in((.10,.30),(.085,.72),(.04,.95),(-.03,1),(-.055,.97)): P.append([(sx*(mw/2+.02)+mw/2*k*np.sign(math.cos(a))*abs(math.cos(a))**.6,yy,mh/2*k*np.sign(math.sin(a))*abs(math.sin(a))**.6) for a in LS(0,2*math.pi,15)[:-1]])
        g.grid('paint' if not o.get('mblack') else 'black',P,(1,1,1) if not o.get('mblack') else (.05,.05,.05),cv=True,flip=False); g.poly('black',[(x,y,z) for x,y,z in P[0]][::-1] if 0 else P[0][::-1],(.05,.05,.05)); g.poly('carglass',[(x*1,y,z) for x,y,z in P[-1]],(.9,.9,.9)); g.box('black',min(0,sx*.05)-.02*(sx>0),-.02,-.055,max(0,sx*.05)+.02*(sx<0),.05,.0,(.04,.04,.04)); g.pop()
        # lamps
        c.patch('black',quadgrid(lambda x,z:front(sk,1,sx*x,z),o['head_o'],5,9),(.02,.02,.022),.0035)
        q=[np.array(a) for a in o['head_o']]; m_=sum(q)/4; inn=[tuple(m_+(a-m_)*np.array([.95,.86])) for a in q]; gr=quadgrid(lambda x,z:front(sk,1,sx*x,z),inn,9,17); col=np.ones((9,17,3))
        for i in range(9):
            for j in range(17): v=(i-4)/3.3; q=max(math.exp(-(((j-c0)/s0)**2+v*v)**2*1.6)*k0 for c0,s0,k0 in((11.6,3.6,1),(4.4,3.2,.8))); col[i,j]=np.array((.17,.175,.185))+np.array((.74,.74,.72))*q-.10*(i%2)*(q<.3)
        c.patch('headlight',gr,col,.0055)
        if 'ind' in o: c.patch('trim',quadgrid(lambda x,z:front(sk,1,sx*x,z),o['ind'],3,4),(.55,.22,.03),.007)
        c.patch('black',quadgrid(lambda x,z:front(sk,-1,sx*x,z),o['tail_o'],6,7),(.02,.02,.02),.0035); q=[np.array(a) for a in o['tail_o']]; m_=sum(q)/4; inn=[tuple(m_+(a-m_)*np.array([.93,.93])) for a in q]; gr=quadgrid(lambda x,z:front(sk,-1,sx*x,z),inn,9,8); col=np.ones((9,8,3))*.9
        rv=o.get('rev',(.35,.5))
        for i in range(9):
            v=i/8
            if rv[0]<=v<=rv[1]: col[i,:]=(1,1,1)
            else: col[i,::3]*=.72
        c.patch('taillight',gr,col,.0055)
        k0,k1=int(rv[0]*8)+0,int(rv[1]*8)+1; c.patch('trim',[r_[1:-1] for r_ in gr[k0:k1+1]],(.62,.62,.60),.0075)
        if 'side_tail' in o: c.patch('taillight',quadgrid(lambda y,z:side(sk,sx,y,z),o['side_tail'],6,4),(.85,.85,.85),.005)
        if 'side_head' in o: c.patch('headlight',quadgrid(lambda y,z:side(sk,sx,y,z),o['side_head'],4,5),(.55,.55,.55),.005)
        # small amber marker on the front corner
        c.patch('trim',quadgrid(lambda y,z:side(sk,sx,y,z),((yf-.36,sill+.27),(yf-.25,sill+.27),(yf-.25,sill+.31),(yf-.36,sill+.31)),2,3),(.50,.18,.02),.004); c.patch('trim',quadgrid(lambda y,z:side(sk,sx,y,z),((yb+.25,sill+.27),(yb+.36,sill+.27),(yb+.36,sill+.31),(yb+.25,sill+.31)),2,3),(.35,.015,.012),.004)
        # bumper seams
        c.ribbon('black',vline(sx,seg2([(yf-.44,sill+.02),(yf-.44,o['bz'][0]),(yf-.16,o['bz'][0]+.015)],5)),.006,GAPC); c.ribbon('black',vline(sx,seg2([(yb+.42,sill+.02),(yb+.42,o['bz'][1]),(yb+.14,o['bz'][1]+.015)],5)),.006,GAPC)
    for sy,k in((1,0),(-1,1)):
        if o.get('bline',1): c.ribbon('black',[front(sk,sy,x,o['bz'][k]-(o.get('bdip',.0) if abs(x)<h*.5 else 0)) for x in LS(-h*.80,h*.80,21)],.008,GAPC)
        if 'wrap' in o:
            z,w_,mat,col,back=o['wrap'][k]; e=yf-.02 if sy>0 else yb+.02; P=[side(sk,-1,e-sy*q,z) for q in LS(back,.16,5)]+[front(sk,sy,x,z) for x in LS(-h*.86,h*.86,19)]+[side(sk,1,e-sy*q,z) for q in LS(.16,back,5)]; c.ribbon(mat,P,w_,col,.022); c.ribbon('black',P,w_+.03,(.02,.02,.02),.010)
    # fuel door
    fy,fz=o['fuel']; c.ribbon('black',[side(sk,-1,fy+.085*np.sign(math.cos(a))*abs(math.cos(a))**.4,fz+.085*np.sign(math.sin(a))*abs(math.sin(a))**.4) for a in LS(0,2*math.pi,21)[:-1]],.005,GAPC,closed=True)
    # bonnet and boot shut lines
    hx=c.h*.80*.975; yc=cab['yc']; yn=yf-o.get('hoody',.20)
    for sx in(1,-1): c.ribbon('black',[top(sk,sx*(hx-.0-.05*max(0,(y-yn+.4)/.4)**2*(y>yn-.4)),y) for y in LS(yc+.16,yn,18)],.008,GAPC)
    c.ribbon('black',[top(sk,x,yn+.03*(1-(x/hx)**2)) for x in LS(-hx+.05,hx-.05,17)],.009,GAPC); c.ribbon('black',[top(sk,x,yc+.165+.12*(1-(x/hx)**2)) for x in LS(-hx,hx,17)],.030,(.02,.02,.02))
    if o.get('boot'):
        y1=cab['yd']-.10; y0=yb+.17; bx=hx*.93
        for sx in(1,-1): c.ribbon('black',[top(sk,sx*bx,y) for y in LS(y0,y1,10)],.007,GAPC)
        c.ribbon('black',[top(sk,x,y1-.04*(1-(x/bx)**2)) for x in LS(-bx,bx,15)],.02,(.02,.02,.02))
        for sx in(1,-1): c.ribbon('black',[front(sk,-1,sx*(bx-.03),z) for z in LS(o['bootz'],d['deck']-.05,8)],.007,GAPC)
        c.ribbon('black',[front(sk,-1,x,o['bootz']) for x in LS(-bx+.03,bx-.03,15)],.007,GAPC)
    if o.get('gate'):
        z0,z1,bx=o['gate']; tr=lambda z:bx*(1-.10*max(0,(z-d['belt'])/(d['roof']-d['belt'])))
        for sx in(1,-1): c.ribbon('black',[front(sk,-1,sx*tr(z),z) for z in LS(z0,z1,14)],.008,GAPC)
        c.ribbon('black',[front(sk,-1,x,z0) for x in LS(-bx,bx,15)],.008,GAPC)
    # rubber round windscreen and rear glass
    def glassrim(y0,y1,x0,x1,z0,z1,sy,w=.024):
        P=[]; k=9
        for t in LS(0,1,k): P.append((x0+(x1-x0)*t,z0+(z1-z0)*t))
        L_=[front(sk,sy,-x,z) for x,z in P]; R_=[front(sk,sy,x,z) for x,z in P]; c.ribbon('black',L_,w,RUB,.004); c.ribbon('black',R_,w,RUB,.004); c.ribbon('black',[front(sk,sy,x,z1+.012*(1-(x/x1)**2)) for x in LS(-x1,x1,13)],w,RUB,.004)
    zb=b(yc); glassrim(0,0,c.h*.855,c.h*o['xr']*.95,zb+.045,d['roof']-.10,1)
    if o.get('rim'): glassrim(0,0,*o['rim'],-1)
    # wipers
    for x0,x1,q in ((-.62,-.02,.0),(-.05,.55,.02)):
        P=[front(sk,1,c.h*(x0+(x1-x0)*t),zb+.115+.03*t+.05*t*(1-t)) for t in LS(0,1,8)]; c.ribbon('black',P,.018,(.012,.012,.012),.012); P=[front(sk,1,c.h*(x0+(x1-x0)*t*.55),zb+.075+.05*t) for t in LS(0,1,5)]; g.tube('black',[p+n*.022 for p,n in P],.007,4,(.012,.012,.012))
    if 'grille' in o:
        q=o['grille']; c.patch('black',quadgrid(lambda x,z:front(sk,1,x,z),q[0],6,13),(.012,.012,.013),.004); (x0,z0),(x1,_),(x2,z1),(x3,_)=q[0]
        for t in LS(.12,.88,q[1]): z=z0+(z1-z0)*t; w_=x1+(x2-x1)*t; c.ribbon('metal',[front(sk,1,x,z) for x in LS(-w_*.97,w_*.97,13)],q[2],q[3],.010)
        if q[4]: e=[front(sk,1,*p) for p in seg2([q[0][0],q[0][1],q[0][2],q[0][3],q[0][0]],7)[:-1]]; c.ribbon('metal',e,.022,q[4],.012,closed=True)
    for q,col in o.get('intake',[]): c.patch('black',quadgrid(lambda x,z:front(sk,1,x,z),q,4,13),col,.004)
    for q,col in o.get('rpatch',[]): c.patch('black',quadgrid(lambda x,z:front(sk,-1,x,z),q,4,13),col,.006)
    for sx,z,x in o.get('fog',[]): p,_=front(sk,1,sx*x,z); g.pushm(np.array([[1,0,0,p[0]],[0,0,1,p[1]-.01],[0,-1,0,p[2]],[0,0,0,1.]])); g.pop(); c.patch('headlight',[[front(sk,1,sx*x+.05*q*math.cos(a),z+.045*q*math.sin(a)) for a in LS(0,2*math.pi,11)] for q in(.02,1)],(.5,.5,.5),.008)
    # plate, exhaust, third brake lamp
    pz=o['plate']; p,_=front(sk,-1,0,pz); y=p[1]-.018; g.box('black',-.17,y,pz-.09,.17,y+.03,pz+.09,(.03,.03,.03)); g.poly('trim',[(.152,y-.003,pz-.076),(-.152,y-.003,pz-.076),(-.152,y-.003,pz+.076),(.152,y-.003,pz+.076)][::-1] if 0 else [(-.152,y-.003,pz-.076),(.152,y-.003,pz-.076),(.152,y-.003,pz+.076),(-.152,y-.003,pz+.076)],(.62,.63,.62)); g.text('trim',o['tag'],0,y-.004,pz-.005,.085,(.03,.05,.14),OSW,.0005); g.box('trim',-.15,y-.0045,pz+.05,.15,y-.004,pz+.072,(.05,.10,.25))
    if 'exh' in o: x,z=o['exh']; g.pushm(np.array([[1,0,0,x],[0,0,1,yb+.02],[0,1,0,z],[0,0,0,1.]])); g.lathe('metal',[(.026,.25),(.026,.0),(.021,.0),(.02,.12)],10,(.22,.20,.18)); g.pop()
    if 'chmsl' in o: x,z=o['chmsl']; c.patch('taillight',quadgrid(lambda a,e:front(sk,-1,a,e),((-x,z-.012),(x,z-.012),(x,z+.012),(-x,z+.012)),2,7),(.6,.6,.6),.006)
    # sump, axles, so it is not hollow underneath
    g.box('black',-h*.62,yb+.35,sill-.07,h*.62,yf-.4,sill+.02,(.025,.024,.023))
    for y in ws: g.pushm(np.array([[0,0,1,-h*.8],[0,1,0,y],[-1,0,0,r],[0,0,0,1.]])); g.cyl('black',0,0,0,.035,h*1.6,6,(.03,.03,.03)); g.pop()
    ant=o.get('ant')
    if ant: x,y=ant; p,_=top(sk,x,y); g.tube('black',[p-[0,0,.02],p+[0,-.05,.24 if y<yc else .7]],[.006,.002],5,(.02,.02,.02))
def far(c,name,extra=None,dy=0):
    "simple version for the distance: one subdivision, flat colours, wheels as discs"
    verts,faces,cr,fm,cuts=c.cage; (V,N,T,mi),_=evalmesh(verts,faces,cr,1,(),fm,.52); d=c.d; h=c.h; f=Car(name); g=f.g; r=d['r']; o=c.o
    for k,mat,col in((0,'paint',(1,1,1)),(1,'trim',(.035,.042,.048)),(2,'trim',BLK),(3,'trim',BLK)):
        t=T[mi==k]
        if len(t): t,u=np.unique(t,return_inverse=True)[0],np.unique(t,return_inverse=True)[1].reshape(-1,3); f.P.append((mat,V[t],N[t],u,np.array([[q*(1-.4*max(0,1-(p[2]-d['sill'])/.2)) for q in col] for p in V[t]])))
    sk=Skin(V,N,T)
    for sx in(1,-1):
        for y in (y for y in d['wheels'] if abs(y)<d['yf']):
            for q,off,col,n in((r+.055,.004,(.012,.012,.012),14),(r,.012,(.05,.05,.05),12),(r*.62,.02,(.30,.30,.31),10)):
                p=[(sx*(h+off),y+q*math.cos(a),max(.0,r+q*math.sin(a))) for a in LS(0,2*math.pi,n+1)[:-1]]; g.poly('trim',p[::sx],col)
        for q,sy,mat,col in((o['head_o'],1,'trim',(.55,.56,.57)),(o['tail_o'],-1,'trim',(.22,.012,.010))): f.patch(mat,quadgrid(lambda x,z:front(sk,sy,sx*x,z),q,2,3),col,.012)
    if 'grille' in o: f.patch('trim',quadgrid(lambda x,z:front(sk,1,x,z),o['grille'][0],2,5),(.03,.03,.03),.012)
    g.box('trim',-h*.6,d['yb']+.3,.12,h*.6,d['yf']-.3,d['sill']+.02,(.015,.015,.015)); p,_=front(sk,-1,0,o['plate']); g.poly('trim',[(-.15,p[1]-.03,o['plate']-.07),(.15,p[1]-.03,o['plate']-.07),(.15,p[1]-.03,o['plate']+.07),(-.15,p[1]-.03,o['plate']+.07)],(.6,.6,.6))
    if extra: extra(g)
    f.flush(dy)
def want(n): return not ONLY or n in ONLY
# ---- the cars -------------------------------------------------------------------------------------
CARS={}
CARS['sedan']=dict(L=4.82,W=1.83,z=(.245,.93,1.455,.80,.985),w=(-1.36,1.42),r=.325,cab=dict(yc=1.02,yh=.30,st=[(-1.02,-.74,'g'),(-.17,-.17,'b'),(-.07,-.07,'g')],ycr=-1.32,yr=-1.02,yd=-1.72),b=dict(brise=.045,xr=.715,rdrop=.035,nose=.12,tail=.07),
  o=dict(doors=[[(.98,.92),(1.0,.62),(.90,.33)],[(-.12,.95),(-.12,.33)],[(-1.13,.96),(-1.02,.74),(-.93,.60),(-.90,.33)]],handles=[(.03,.80),(-.83,.825)],mirror=(.86,1.0),head_o=((.42,.615),(.82,.645),(.80,.765),(.43,.715)),ind=((.70,.655),(.795,.665),(.785,.745),(.715,.74)),tail_o=((.42,.735),(.815,.70),(.81,.875),(.47,.895)),side_tail=((-2.36,.72),(-2.20,.735),(-2.20,.86),(-2.36,.87)),rev=(.38,.5),bz=(.585,.645),fuel=(-1.62,.80),boot=1,bootz=.672,
    grille=(((-.36,.60),(.36,.60),(.33,.695),(-.33,.695)),4,.008,(.13,.13,.135),(.30,.30,.31)),intake=[(((-.50,.30),(.50,.30),(.45,.41),(-.45,.41)),(.012,.012,.012)),(((.60,.33),(.75,.34),(.74,.42),(.60,.41)),(.015,.015,.015)),(((-.75,.34),(-.60,.33),(-.60,.41),(-.74,.42)),(.015,.015,.015))],fog=[(1,.375,.675),(-1,.375,.675)],rpatch=[(((-.60,.26),(.60,.26),(.55,.34),(-.55,.34)),(.02,.02,.02))],plate=.79,tag='DRV 4182',exh=(.52,.24),chmsl=(.12,1.33),strip=(.53,.045,(.05,.05,.05)),rim=(.70,.60,1.07,1.36),quarter=[(-.86,-.66)],hoody=.26),seats=[(.02,.36,[(-.36,.50),(.36,.50)]),(-.86,.34,[(0,1.25)])],wheel=(.42,.86))
CARS['suv']=dict(L=4.70,W=1.88,z=(.34,1.06,1.73,.98,1.06),w=(-1.31,1.40),r=.365,cab=dict(yc=1.02,yh=.46,st=[(-1.88,-1.80,'g'),(-1.27,-1.24,'b'),(-1.15,-1.12,'g'),(-.24,-.24,'b'),(-.13,-.13,'g')],ycr=-2.04,yr=-1.93,yd=-2.24),b=dict(xr=.775,rdrop=.03,rtap=.97,nose=.10,tail=.06,crown=.03,drop=.06,sh=.85,ce=.55,rb=(.055,.09,.05,.03)),
  o=dict(doors=[[(1.0,1.04),(1.02,.72),(.93,.42)],[(-.185,1.05),(-.185,.42)],[(-1.21,1.05),(-1.17,.86),(-.93,.70),(-.86,.42)]],handles=[(-.03,.92),(-.98,.92)],mirror=(.86,1.15),ms=(.22,.17),mblack=1,hcol=(.04,.04,.04),head_o=((.52,.76),(.86,.77),(.855,.90),(.53,.89)),ind=((.75,.775),(.85,.78),(.845,.885),(.755,.88)),tail_o=((.70,.80),(.86,.80),(.825,1.08),(.72,1.08)),rev=(.25,.42),bz=(.70,.66),fuel=(-1.70,.90),gate=(.70,1.665,.755),clad=(.055,.055,.057),
    grille=(((-.47,.76),(.47,.76),(.47,.885),(-.47,.885)),3,.018,(.16,.16,.165),None),intake=[(((-.58,.42),(.58,.42),(.55,.53),(-.55,.53)),(.012,.012,.012))],fog=[(1,.50,.70),(-1,.50,.70)],rpatch=[(((-.78,.40),(.78,.40),(.78,.50),(-.78,.50)),(.045,.045,.047)),(((-.26,.82),(.26,.82),(.26,1.02),(-.26,1.02)),(.02,.02,.02))],plate=.915,tag='EKM 7730',exh=(.55,.33),chmsl=(.14,1.655),rim=(.72,.66,1.13,1.62),strip=(.71,.09,(.055,.055,.057)),wrap=[(.60,.15,'black',(.055,.055,.057),.36),(.585,.14,'black',(.055,.055,.057),.42)],hoody=.17,ant=(-.62,-1.2)),seats=[(.0,.55,[(-.37,.52),(.37,.52)]),(-.92,.55,[(0,1.32)])],wheel=(.42,1.10))
CARS['pickup']=dict(L=5.78,W=2.0,z=(.44,1.16,1.88,1.09,1.17),w=(-1.78,1.84),r=.39,cab=dict(yc=1.36,yh=.82,st=[(-.62,-.60,'g'),(-.11,-.10,'b'),(-.01,.0,'g')],ycr=-.84,yr=-.80,yd=-.95),b=dict(xr=.775,rdrop=.03,rtap=.96,nose=.08,tail=.03,crown=.035,drop=.05,sh=.8,ce=.6,bedtop=-1.06,rb=(.10,.125,.125,.115)),
  o=dict(doors=[[(1.36,1.14),(1.37,.80),(1.30,.52)],[(-.06,1.15),(-.06,.52)],[(-.70,1.15),(-.70,.52)]],handles=[(.10,1.00)],mirror=(1.18,1.28),ms=(.24,.22),mblack=1,hcol=(.04,.04,.04),head_o=((.60,.84),(.90,.85),(.89,1.00),(.60,1.00)),ind=((.80,.855),(.89,.86),(.885,.99),(.81,.99)),tail_o=((.80,.78),(.93,.78),(.915,1.08),(.80,1.08)),rev=(.38,.55),bz=(.78,.72),bline=0,fuel=(-1.10,.98),
    grille=(((-.55,.82),(.55,.82),(.55,1.00),(-.55,1.00)),3,.022,(.24,.24,.245),(.33,.33,.34)),intake=[(((-.60,.47),(.60,.47),(.56,.57),(-.56,.57)),(.012,.012,.012))],plate=.60,tag='CBR 2609',exh=(.62,.42),chmsl=(.16,1.80),rim=(.70,.68,1.26,1.76),wrap=[(.665,.17,'metal',(.36,.36,.36),.40),(.615,.17,'metal',(.30,.29,.28),.02)],hoody=.15,strip=(.72,.05,(.05,.05,.05))),seats=[(.22,.66,[(-.40,.52),(.40,.52)]),(-.62,.66,[(0,1.3)])],wheel=(.72,1.20))
CARS['minivan']=dict(L=5.08,W=1.96,z=(.27,1.03,1.76,.90,1.03),w=(-1.44,1.60),r=.34,cab=dict(yc=1.50,yh=.68,st=[(-2.10,-2.03,'g'),(-1.23,-1.21,'b'),(-1.13,-1.11,'g'),(-.04,-.02,'b'),(.06,.08,'g')],ycr=-2.26,yr=-2.12,yd=-2.42),b=dict(xr=.79,rdrop=.045,nose=.13,tail=.07,crown=.05,drop=.10,rb=(.07,.10,.05,.03)),
  o=dict(doors=[[(1.42,1.01),(1.42,.62),(1.28,.35)],[(.01,1.03),(.01,.35)],[(-1.17,1.03),(-1.17,.76),(-1.06,.60),(-1.0,.35)]],handles=[(.16,.86),(-.14,.86)],mirror=(1.30,1.10),ms=(.21,.16),head_o=((.42,.66),(.86,.72),(.80,.86),(.44,.78)),ind=((.73,.715),(.845,.735),(.79,.84),(.735,.82)),tail_o=((.72,.74),(.885,.74),(.84,1.08),(.74,1.08)),rev=(.28,.42),bz=(.62,.66),fuel=(-2.05,.88),gate=(.69,1.69,.78),
    grille=(((-.36,.66),(.36,.66),(.40,.765),(-.40,.765)),3,.010,(.14,.14,.145),(.28,.28,.29)),intake=[(((-.60,.32),(.60,.32),(.52,.45),(-.52,.45)),(.012,.012,.012))],rpatch=[(((-.27,.80),(.27,.80),(.27,1.00),(-.27,1.00)),(.02,.02,.02))],plate=.90,tag='BWN 5518',exh=(.60,.25),chmsl=(.14,1.68),rim=(.76,.68,1.11,1.63),strip=(.55,.06,(.05,.05,.05)),hoody=.27),seats=[(.42,.52,[(-.40,.52),(.40,.52)]),(-.52,.52,[(-.40,.52),(.40,.52)]),(-1.42,.52,[(0,1.3)])],wheel=(.80,1.04))
CARS['hatch']=dict(L=4.05,W=1.68,z=(.25,.93,1.435,.83,.93),w=(-1.23,1.27),r=.295,cab=dict(yc=.92,yh=.30,st=[(-1.38,-1.20,'g'),(-.45,-.45,'b'),(-.35,-.35,'g')],ycr=-1.62,yr=-1.33,yd=-1.91),b=dict(xr=.725,rdrop=.03,nose=.08,tail=.05,crown=.025,drop=.05,sh=.9,ce=.6,rb=(.05,.08,.04,.02)),
  o=dict(doors=[[(.90,.91),(.92,.64),(.84,.32)],[(-.40,.93),(-.40,.60),(-.44,.32)]],handles=[(-.24,.78)],mirror=(.72,1.0),ms=(.17,.12),mblack=1,hcol=(.04,.04,.04),head_o=((.44,.63),(.76,.63),(.75,.75),(.44,.75)),ind=((.655,.635),(.755,.64),(.745,.74),(.66,.74)),tail_o=((.50,.70),(.78,.70),(.775,.87),(.50,.87)),rev=(.38,.55),bz=(.575,.60),bline=0,fuel=(-1.42,.80),gate=(.66,1.36,.64),
    grille=(((-.41,.64),(.41,.64),(.41,.735),(-.41,.735)),4,.007,(.10,.10,.10),None),intake=[(((-.50,.30),(.50,.30),(.48,.38),(-.48,.38)),(.012,.012,.012))],plate=.775,tag='AHH 0347',exh=(.42,.23),chmsl=(.09,1.36),rim=(.62,.57,1.0,1.33),strip=(.52,.055,(.05,.05,.05)),wrap=[(.49,.15,'black',(.06,.06,.062),.34),(.49,.15,'black',(.06,.06,.062),.36)],hoody=.12,ant=(.60,.86)),seats=[(-.02,.34,[(-.33,.48),(.33,.48)]),(-.92,.36,[(0,1.15)])],wheel=(.38,.86))
def make(n,q,only_far=False):
    sill,belt,roof,hood,deck=q['z']; c=build_car(n,q['L'],q['W'],sill,belt,roof,hood,deck,q['cab'],None,q['w'],q['r'],q['b']); o=dict(q['b']); o.update(q['o']); o.setdefault('xr',.70); c.o=o; finish(c,o); interior(c,q['seats'],*q['wheel']); return c
for n in ('sedan','suv','minivan','hatch'):
    if want(n):
        c=make(n,CARS[n])
        if n=='suv':
            for sx in(1,-1): c.g.tube('black',[top(c.sk,sx*.60,y)[0]+[0,0,.045 if -1.75<y<.18 else -.01] for y in(-1.85,-1.72,-1.2,-.5,0,.15,.28)],.016,6,(.05,.05,.05))
        c.flush(); far(c,n+'L')
if want('pickup'):
    q=CARS['pickup']; c=make('pickup',q); g=c.g; h=1.0; z0=.74; y0,y1=-2.80,-1.05; bk=(.045,.045,.047); w=.80
    g.box('black',-w,y0,z0-.03,w,y1,z0,(.06,.06,.06)); [g.box('black',x-.02,y0,z0,x+.02,y1,z0+.018,(.05,.05,.05)) for x in LS(-.72,.72,9)]
    for sx in(1,-1): x=sx*w; g.poly('black',[(x,y0,z0),(x,y1,z0),(x,y1,1.19),(x,y0,1.19)][::sx],bk); X=sorted((sx*.785,sx*.945)); g.box('black',X[0],y0-.02,1.165,X[1],y1+.02,1.205,(.05,.05,.052)); g.box('black',min(sx*.42,x),-2.18,z0,max(sx*.42,x),-1.38,1.0,bk); c.ribbon('black',[side(c.sk,sx,-1.005,z) for z in LS(.50,1.17,8)],.028,(.012,.012,.012)); c.ribbon('black',[front(c.sk,-1,sx*.775,z) for z in LS(.74,1.17,6)],.010,(.012,.012,.012))
    g.poly('black',[(-w,y1,z0),(w,y1,z0),(w,y1,1.19),(-w,y1,1.19)][::-1],bk); g.poly('black',[(-w,y0,z0),(w,y0,z0),(w,y0,1.19),(-w,y0,1.19)],bk); g.box('black',-.80,-2.90,1.16,.80,-2.78,1.20,(.05,.05,.052)); p=[front(c.sk,-1,x,1.0) for x in LS(-.12,.12,3)]; c.ribbon('black',p,.07,(.03,.03,.03),.006); c.flush()
    far(c,'pickupL',lambda g:(g.box('trim',-.82,-2.80,1.13,.82,-1.05,1.185,(.03,.03,.032)),))
# ---- bodies made from stacked plan outlines: bus, box, engines -----------------------------------------
def plan(L,W,levels,rf=.30,rb=.20,rake=None,bow=.08,nc=5,ny=8):
    "levels [(z,inset)]; rake(z) moves the nose back. returns grid P[level][k], outward faces when used with flip=False"
    R=[]
    for z,q in levels:
        w,l=W/2-q,L/2-q; o=[]
        def arc(cx,cy,a0,r): 
            for t in LS(0,1,nc): a=a0+t*math.pi/2; o.append((cx+r*math.cos(a),cy+r*math.sin(a)))
        r1,r2=max(.02,rf-q*.3),max(.02,rb-q*.3); arc(w-r1,l-r1,0,r1); o+=[(x,l) for x in LS(w-r1,-(w-r1),6)[1:-1]]; arc(-(w-r1),l-r1,math.pi/2,r1); o+=[(-w,y) for y in LS(l-r1,-(l-r2),ny)[1:-1]]; arc(-(w-r2),-(l-r2),math.pi,r2); o+=[(x,-l) for x in LS(-(w-r2),w-r2,6)[1:-1]]; arc(w-r2,-(l-r2),1.5*math.pi,r2); o+=[(w,y) for y in LS(-(l-r2),l-r1,ny)[1:-1]]
        k=rake(z) if rake else 0; R.append([(x,y+(bow*(1-(x/w)**2)-k)*max(0,min(1,(y-l+.9)/.9)) ,z) for x,y in o])
    return np.array(R)
class Shell(Car):
    "car-like object whose skin is a plan body"
    def __init__(s,name,P,mat,colfn,cap=True):
        super().__init__(name); n,m,_=P.shape; V=P.reshape(-1,3); T=[]
        for i in range(n-1):
            for j in range(m): a,b=i*m+j,i*m+(j+1)%m; T+=[[a,b,b+m],[a,b+m,a+m]]
        T=np.array(T); fn=np.cross(V[T[:,1]]-V[T[:,0]],V[T[:,2]]-V[T[:,0]]); N=np.zeros_like(V); [np.add.at(N,T[:,k],fn) for k in range(3)]; N/=np.linalg.norm(N,axis=1)[:,None]+1e-9; s.sk=Skin(V,N,T); s.P.append((mat,V,N,T,np.array([colfn(v) for v in V])))
        if cap: s.g.poly(mat,[tuple(q) for q in P[-1]],colfn(P[-1][0])); s.g.poly('black',[tuple(q) for q in P[0][::-1]],BLK)
def spatch(c,mat,sx,y0,y1,z0,z1,col,off=.004,n=2,m=3): c.patch(mat,quadgrid(lambda y,z:side(c.sk,sx,y,z),((y0,z0),(y1,z0),(y1,z1),(y0,z1)),n,m),col,off)
def fpatch(c,mat,sy,x0,x1,z0,z1,col,off=.004,n=4,m=9): c.patch(mat,quadgrid(lambda x,z:front(c.sk,sy,x,z),((x0,z0),(x1,z0),(x1,z1),(x0,z1)),n,m),col,off)
def fdisc(c,mat,sy,x,z,r,col,off=.01): c.patch(mat,[[front(c.sk,sy,x+r*q*math.cos(a),z+r*q*math.sin(a)) for a in LS(0,2*math.pi,13)] for q in(.03,1)],col,off)
Rr=np.random.default_rng(4); jit=lambda col,a=.06:tuple(q*(1+Rr.uniform(-a,a)) for q in col)
if want('truck'):
    # cab of a cutaway delivery truck
    q=dict(L=3.0,W=2.0,z=(.46,1.34,2.12,1.24,1.36),w=(-9,.46),r=.42,cab=dict(yc=.66,yh=.20,st=[(-.84,-.82,'g')],ycr=-1.20,yr=-1.18,yd=-1.42),b=dict(xr=.80,rdrop=.02,rtap=.99,nose=.08,tail=.02,crown=.04,drop=.06,sh=.7,ce=.5,rb=(.02,.02,.02,.02)),
      o=dict(doors=[[(.60,1.32),(.62,.9),(.30,.58)],[(-.90,1.33),(-.90,.58)]],handles=[(-.74,1.12)],mirror=(.50,1.55),ms=(.20,.36),mblack=1,hcol=(.04,.04,.04),head_o=((.56,.90),(.86,.91),(.85,1.08),(.56,1.08)),ind=((.75,.915),(.85,.92),(.84,1.07),(.76,1.07)),tail_o=((.80,.80),(.85,.80),(.85,.82),(.80,.82)),bz=(.80,.60),bline=0,fuel=(-1.15,.9),grille=(((-.50,.84),(.50,.84),(.50,1.12),(-.50,1.12)),5,.014,(.12,.12,.12),(.10,.10,.10)),plate=.7,tag='HVL 2046',wrap=[(.68,.18,'black',(.05,.05,.05),.36),(.6,.02,'black',(.03,.03,.03),.02)],hoody=.16),seats=[(-.55,.86,[(-.45,.52),(.45,.52)])],wheel=(-.02,1.42))
    c=make('truck',q); g=c.g; dy=2.30; g.m.pop('__',None); c.flush(dy); far(c,'truckL',None,dy); t=Shell('truck',plan(4.98,2.42,[(.98,0),(1.02,0),(3.18,0),(3.235,.012),(3.25,.05)],.06,.03,bow=0,nc=3,ny=7)+np.array([0,-1.31,0]),'trim',lambda v:tuple(np.array((.60,.60,.585))*(1-.30*max(0,1-(v[2]-.98)/.5)))); g=t.g; y0,y1=-3.8,1.18
    for sx in(1,-1):
        for y in LS(y0+.03,y1-.03,9): t.ribbon('trim',[side(t.sk,sx,y,z) for z in LS(1.03,3.17,4)],.035,(.50,.50,.49),.006)
        for z,w in((1.03,.10),(3.17,.09)): t.ribbon('metal',[side(t.sk,sx,y,z) for y in LS(y0+.02,y1-.02,8)],w,(.42,.42,.42),.009)
        [spatch(t,'taillight' if y<0 else 'trim',sx,y,y+.10,3.11,3.15,(.8,.8,.8) if y<0 else (.5,.2,.03),.016) for y in(y0+.08,y1-.2)]
        g.box('black',min(sx*.40,sx*.50),y0+.1,.62,max(sx*.40,sx*.50),2.0,.84,(.03,.03,.03)); g.box('metal',min(sx*.72,sx*1.13),-.55,.42,max(sx*.72,sx*1.13),.55,.86,(.30,.29,.28)); g.box('black',min(sx*.7,sx*1.16),-2.62,.22,max(sx*.7,sx*1.16),-2.60,.95,(.03,.03,.03)); g.box('taillight',min(sx*.86,sx*1.06),y0-.01,.72,max(sx*.86,sx*1.06),y0+.05,.84); g.box('trim',min(sx*.70,sx*.84),y0-.01,.72,max(sx*.70,sx*.84),y0+.05,.84,(.6,.6,.58))
    for z in LS(1.05,3.02,8): g.box('trim',-1.10,y0-.014,z,1.10,y0+.0,z+.262,jit((.56,.56,.545),.05)); 
    g.box('metal',-1.19,y0-.03,.99,1.19,y0+.01,1.05,(.35,.35,.35)); g.box('metal',-1.19,y0-.02,1.03,-1.10,y0+.01,3.2,(.42,.42,.42)); g.box('metal',1.10,y0-.02,1.03,1.19,y0+.01,3.2,(.42,.42,.42)); g.box('metal',-.10,y0-.05,1.10,.10,y0-.01,1.18,(.2,.2,.2)); g.box('metal',-1.05,y0-.06,.46,1.05,y0+.05,.58,(.25,.24,.23)); [g.box('metal',x-.04,y0-.0,.55,x+.04,y0+.1,.98,(.22,.21,.2)) for x in(-.8,.8)]; g.pushm(np.array([[0,0,1,-1.0],[0,1,0,-1.85],[-1,0,0,.42],[0,0,0,1.]])); g.cyl('black',0,0,0,.06,2.0,6,(.03,.03,.03)); g.pop(); g.box('trim',-.15,y0-.055,.62,.15,y0-.05,.77,(.6,.6,.6)); t.flush()
    f=G(); f.box('trim',-1.21,-3.8,.98,1.21,1.18,3.25,(.56,.56,.55)); f.box('trim',-1.10,-3.82,1.02,1.10,-3.80,3.1,(.46,.46,.45)); f.box('trim',-1.0,-3.7,.45,1.0,1.1,.98,(.03,.03,.03)); [f.poly('trim',[(sx*1.10,-1.85+.42*math.cos(a),.42+.42*math.sin(a)) for a in LS(0,6.283,13)[:-1]][::sx],(.04,.04,.04)) for sx in(1,-1)]; f.objects('truckL')
WHT=(.58,.585,.575); GRN=(.075,.17,.14)
def seatrow(g,x,y,z,w,col,fr=(.12,.12,.125),back=.66,mat='cloth'):
    g.push(x,y,z); g.box(mat,-w/2,-.02,.38,w/2,.42,.47,col); g.grid(mat,[[(xx,-.06-.12*t-.02*math.cos(xx/w*6.28),.44+back*t) for t in LS(0,1,4)] for xx in LS(-w/2,w/2,5)],col); g.grid('trim',[[(xx,.015-.12*t,.44+back*t) for t in LS(0,1,3)] for xx in LS(-w/2,w/2,2)][::-1],fr) if 0 else g.box('trim',-w/2,-.20,.50,w/2,-.15,.44+back,fr); g.box('trim',-.05,.0,0,.05,.35,.38,fr); g.pop()
if want('bus'):
    L,W=12.1,2.55; lv=[(.34,.05),(.40,.01),(.62,0),(1.0,0),(1.6,0),(2.2,0),(2.62,0),(2.80,.025),(2.95,.09),(3.05,.21),(3.11,.42),(3.14,.80)]; P=plan(L,W,lv,.34,.16,lambda z:.05+.10*max(0,z-.9),.10,6,14)
    c=Shell('bus',P,'paint',lambda v:tuple(np.array(WHT)*(1-.30*max(0,1-(v[2]-.34)/.45)))); sk=c.sk; g=c.g; dk=(.02,.022,.024)
    for sx in(1,-1):
        c.ribbon('trim',[side(sk,sx,y,1.02) for y in LS(-5.9,5.75,22)],.12,GRN,.004); c.ribbon('trim',[side(sk,sx,y,.90) for y in LS(-5.9,5.75,22)],.035,(.16,.27,.24),.005); c.ribbon('black',[side(sk,sx,y,.62) for y in LS(-5.9,5.75,22)],.010,(.03,.03,.03),.004); c.ribbon('black',[side(sk,sx,y,2.62) for y in LS(-5.9,5.6,22)],.010,(.05,.05,.05),.004)
        [c.ribbon('black',[side(sk,sx,y,z) for z in LS(.42,.98,4)],.008,(.05,.05,.05),.004) for y in(-5.3,-4.6,-3.9,-1.6,-.4,.7,1.9)]
        for y0,y1 in ([(-5.35,-3.95),(-3.87,-2.55),(-2.47,-1.15),(-1.07,.25),(.33,1.60),(1.68,2.75),(2.83,3.90),(4.05,5.05)] if sx<0 else [(-5.35,-3.95),(-3.87,-2.55),(-2.47,-1.35),(.42,1.60),(1.68,2.75),(2.83,3.92)]):
            spatch(c,'black',sx,y0,y1,1.28,2.44,dk,.006,3,5); spatch(c,'trainglass',sx,y0+.05,y1-.05,1.33,2.39,(1,1,1),.011,3,5); c.ribbon('black',[side(sk,sx,y,2.06) for y in(y0+.05,(y0+y1)/2,y1-.05)],.03,dk,.014)
        for y in(-2.75,3.35): # wheel openings
            c.patch('black',[[side(sk,sx,y+.60*q*math.cos(a),max(.36,.48+.60*q*math.sin(a))) for a in LS(-.25,math.pi+.25,17)] for q in(.05,1)],(.010,.010,.010),.006); c.ribbon('black',[side(sk,sx,y+.61*math.cos(a),max(.36,.48+.61*math.sin(a))) for a in LS(-.25,math.pi+.25,19)],.045,(.05,.05,.05),.012)
        c.patch('taillight',quadgrid(lambda x,z:front(sk,-1,sx*x,z),((.98,.92),(1.16,.92),(1.16,1.34),(.98,1.34)),5,3),(.8,.8,.8),.012); fdisc(c,'trim',-1,sx*1.07,.82,.065,(.55,.2,.03)); fdisc(c,'taillight',-1,sx*.98,2.86,.05,(.8,.8,.8))
        fpatch(c,'black',1,*sorted((sx*.74,sx*1.20)),.62,.92,dk,.006,4,6); fdisc(c,'headlight',1,sx*.86,.77,.085,(.9,.9,.88),.014); fdisc(c,'headlight',1,sx*1.04,.77,.085,(.75,.75,.73),.014); fdisc(c,'trim',1,sx*1.155,.77,.04,(.55,.2,.03),.014)
        p,_=side(sk,sx,5.72,2.1); g.tube('black',[p,p+[sx*.10,.30,.10],p+[sx*.20,.34,-.10]],.018,5,(.03,.03,.03)); g.push(p[0]+sx*.20,p[1]+.34,1.78); g.box('black',-.11,-.04,-.22,.11,.04,.24,(.035,.035,.035)); g.poly('carglass',[(-.09,-.045,-.19),(.09,-.045,-.19),(.09,-.045,.21),(-.09,-.045,.21)],(.9,.9,.9)); g.pop()
        [spatch(c,'trim' ,sx,y,y+.09,2.86,2.90,(.5,.2,.03),.006) for y in(5.4,.0)]; spatch(c,'taillight',sx,-5.85,-5.76,2.86,2.90,(.7,.7,.7),.006)
    # doors on the kerb side: dark opening, leaves are a separate model
    for y0,y1 in((4.28,5.38),(-1.05,.12)):
        spatch(c,'black',1,y0,y1,.40,2.52,(.012,.012,.013),.006,4,4)
        for z in(.42,.44): pass
    # windscreen in two panes, destination sign, wipers
    fpatch(c,'black',1,-1.12,1.12,1.02,2.66,dk,.006,8,15); [fpatch(c,'carglass',1,*sorted((sx*.03,sx*1.08)),1.10,2.36,(.9,.9,.9),.012,7,8) for sx in(1,-1)]
    p,_=front(sk,1,0,2.45); g.push(0,p[1]+.02,0,math.pi); g.text('siglight' if 0 else 'trim','CITY LOOP',0,0,2.50,.20,(.85,.42,.06),OSW,.001); g.pop()
    for x0 in(-.95,.08): q=[front(sk,1,x0+.85*t,1.14+.10*t) for t in LS(0,1,6)]; c.ribbon('black',q,.022,(.01,.01,.01),.022)
    fpatch(c,'black',1,-1.12,1.12,.36,.56,(.04,.04,.042),.02,3,11); fpatch(c,'black',-1,-1.14,1.14,.36,.58,(.04,.04,.042),.02,3,11); fpatch(c,'black',-1,-.95,.95,.66,1.62,(.05,.05,.052),.006,6,9); [c.ribbon('black',[front(sk,-1,x,z) for x in LS(-.88,.88,9)],.02,(.02,.02,.02),.012) for z in LS(.74,1.54,12)]; fpatch(c,'black',-1,-1.0,1.0,1.78,2.46,dk,.006,4,9)
    p,_=front(sk,1,0,.70); g.box('black',-.55,p[1]+.02,.52,.55,p[1]+.10,.57,(.03,.03,.03)); [g.tube('metal',[(x,p[1]+.05,.55),(x,p[1]+.06,.92),(x+.25,p[1]+.06,.92),(x+.25,p[1]+.05,.55)],.012,5,(.12,.12,.12)) for x in(-.5,-.12,.25)] # folded bike rack
    g.box('trim',-.85,-3.6,3.10,.85,-1.2,3.34,(.50,.50,.49)); g.box('trim',-.75,-3.4,3.34,.75,-1.4,3.37,(.42,.42,.41)); g.box('trim',-.6,1.4,3.12,.6,2.6,3.20,(.48,.48,.47)); g.box('trim',-.2,-.4,3.13,.2,0,3.19,(.40,.40,.39)); g.box('black',-1.0,-5.6,.22,1.0,5.3,.40,(.025,.025,.025)); g.text('trim','1204',.0,-L/2-.035,2.62,.16,(.05,.05,.05),OSW,.001); c.flush()
    # one door leaf, hinged edge at x=0 along y: 0.55 wide
    d=G(); d.box('black',-.03,0,.40,.03,.55,2.50,(.03,.03,.032)); d.box('trainglass',-.034,.07,.62,.034,.48,2.40,(1,1,1)); d.tube('metal',[(-.06,.44,1.0),(-.06,.44,1.7)],.014,5,(.45,.38,.05)); d.objects('busleaf')
    f=G(); f.box('paint',-1.27,-6.02,.36,1.27,5.98,2.80,WHT); f.box('paint',-1.10,-5.9,2.80,1.10,5.85,3.12,WHT)
    for sx in(1,-1): x=sx*1.28; f.poly('trim',[(x,-5.35,1.3),(x,5.0 if sx<0 else 5.4,1.3),(x,5.0 if sx<0 else 5.4,2.44),(x,-5.35,2.44)][::sx],(.03,.034,.038)); f.poly('trim',[(x,-5.9,.96),(x,5.9,.96),(x,5.9,1.08),(x,-5.9,1.08)][::sx],GRN); [f.poly('trim',[(sx*1.285,y+q*math.cos(a),max(.3,.48+q*math.sin(a))) for a in LS(0,6.283,15)[:-1]][::sx],cc) for y in(-2.75,3.35) for q,cc in((.6,(.012,.012,.012)),)]; [f.poly('trim',[(sx*1.29,y+.48*math.cos(a),.48+.48*math.sin(a)) for a in LS(0,6.283,13)[:-1]][::sx],(.05,.05,.05)) for y in(-2.75,3.35)]; f.poly('trim',[(sx*.98,-6.03,.9),(sx*1.18,-6.03,.9),(sx*1.18,-6.03,1.34),(sx*.98,-6.03,1.34)][::sx],(.22,.01,.01)); f.poly('trim',[(sx*.76,5.99,.68),(sx*1.12,5.99,.68),(sx*1.12,5.99,.86),(sx*.76,5.99,.86)][::-sx],(.55,.55,.55))
    f.poly('trim',[(-1.12,5.99,1.05),(1.12,5.99,1.05),(1.12,5.99,2.78),(-1.12,5.99,2.78)][::-1],(.03,.034,.038)); f.poly('trim',[(-1,-6.03,1.78),(1,-6.03,1.78),(1,-6.03,2.46),(-1,-6.03,2.46)],(.03,.034,.038)); f.objects('busL')
    # cabin seen while riding: floor .40, windows open to the street
    g=G(); w=1.19; fl=.40; C=(.27,.28,.285); g.box('trim',-w,-5.7,fl-.04,w,5.7,fl,(.10,.105,.11)); g.poly('trim',[(-w,-5.7,2.72),(-w,5.7,2.72),(w,5.7,2.72),(w,-5.7,2.72)],(.46,.465,.46)); [g.box('headlight',x-.09,-5.2,2.66,x+.09,4.6,2.70,(.9,.92,.95)) for x in(-.72,.72)]
    for sx in(1,-1):
        X=sorted((sx*w,sx*(w+.06))); wins=[(-5.35,-3.95),(-3.87,-2.55),(-2.47,-1.15),(-1.07,.25),(.33,1.60),(1.68,2.75),(2.83,3.92),(4.05,5.05)] if sx<0 else [(-5.35,-3.95),(-3.87,-2.55),(-2.47,-1.35),(-1.05,.12),(.42,1.60),(1.68,2.75),(2.83,3.92),(4.28,5.38)]; e=-5.7
        for y0,y1 in wins:
            door=sx>0 and y0 in(-1.05,4.28); g.box('trim',X[0],e,fl,X[1],y0,2.72,C); g.box('trim',X[0],y0,2.40,X[1],y1,2.72,C); e=y1
            if not door: g.box('trim',X[0],y0,fl,X[1],y1,1.32,C); g.box('black',X[0]-.01,y0,1.32,X[1]+.01,y1,1.35,(.05,.05,.05)); g.box('black',X[0],y0,2.05,X[1],y1,2.08,(.05,.05,.05))
        g.box('trim',X[0],e,fl,X[1],5.7,2.72,C); g.grid('trim',[[(sx*w,y,2.42),(sx*(w-.10),y,2.58),(sx*(w-.30),y,2.70)] for y in(-5.7,4.2)],(.36,.37,.37),flip=sx<0); g.tube('metal',[(sx*.55,-5.0,2.25),(sx*.55,3.9,2.25)],.016,6,(.55,.46,.06)); g.box('trim',min(sx*.62,sx*w),2.72,fl,max(sx*.62,sx*w),3.98,1.10,(.30,.31,.32)); g.box('trim',min(sx*.62,sx*w),-3.4,fl,max(sx*.62,sx*w),-2.1,1.06,(.30,.31,.32))
    [g.tube('metal',[(x,y,fl),(x,y,2.7)],.016,6,(.55,.46,.06)) for x,y in((-.5,3.9),(.5,3.9),(.55,.28),(.55,-1.2),(-.55,-.4),(-.5,-3.5),(.5,-3.5))]; blue=(.055,.085,.15)
    for y in(-.9,-.1,.7,1.5,2.2): seatrow(g,-.80,y,fl,.78,blue)
    for y in(.62,1.4,2.15): seatrow(g,.80,y,fl,.78,blue)
    for y in(-5.35,-4.55,-3.85): [seatrow(g,x,y,fl+.25,.78,blue) for x in(-.80,.80)]
    g.box('trim',-w,-5.7,fl,w,-3.45,fl+.25,(.10,.105,.11)); g.box('trim',-w,-5.76,fl,w,-5.7,2.72,(.30,.31,.31)); g.box('trim',-w,5.35,fl,w,5.72,1.12,(.045,.045,.047)); g.box('trim',-w,4.02,fl,-.35,4.06,1.35,(.20,.205,.21)); seatrow(g,-.72,4.35,fl+.15,.55,(.05,.05,.052)); g.pushm(np.array([[1,0,0,-.72],[0,.85,.5,5.1],[0,-.5,.85,1.22],[0,0,0,1.]])); g.tube('black',[(.23*math.cos(t),.23*math.sin(t),0) for t in LS(0,6.283,19)],.016,5,BLK); g.box('black',-.22,-.02,-.02,.22,.02,.0,BLK); g.pop(); g.box('trim',.30,4.95,fl,.52,5.2,1.35,(.35,.36,.37)); g.box('trim',-w,5.68,2.36,w,5.74,2.72,(.05,.05,.05)); g.box('trim',-.03,5.70,1.12,.03,5.76,2.4,(.05,.05,.05)); g.objects('busin')
# ---- railroad ---------------------------------------------------------------------------------------
STL=(.31,.32,.325); RST=(.15,.085,.055); GRM=(.045,.040,.036)
def bogie(g,y,wb=2.4,r=.46,ax=2,col=GRM,det=1):
    ys=[y+(i-(ax-1)/2)*wb/(ax-1) for i in range(ax)]
    for s in(1,-1):
        X=sorted((s*.92,s*1.08)); n=len(ys)
        g.poly('trim',[(s*1.08,ys[0]-.42,.34),(s*1.08,ys[0]-.25,.62),(s*1.08,y-.5,.72),(s*1.08,y+.5,.72),(s*1.08,ys[-1]+.25,.62),(s*1.08,ys[-1]+.42,.34),(s*1.08,ys[-1]-.35,.40),(s*1.08,y+.35,.26),(s*1.08,y-.35,.26),(s*1.08,ys[0]+.35,.40)][::s],col); g.box('trim',X[0],ys[0]-.42,.34,X[1]-.002 if s>0 else X[1],ys[-1]+.42,.60,col)
        for q in ys:
            g.pushm(np.array([[0,0,s,s*.70],[0,1,0,q],[-s,0,0,r],[0,0,0,1.]])); g.lathe('metal',[(r+.028,-.01),(r,.02),(r,.12),(r*.80,.12),(r*.70,.06),(r*.22,.10),(0,.11)],16,(.16,.13,.11)); g.pop()
            if det: g.box('trim',min(s*1.06,s*1.16),q-.13,r-.12,max(s*1.06,s*1.16),q+.13,r+.12,(.06,.05,.045))
        if det: [g.cyl('trim',s*1.02,y+o,.40,.07,.24,8,(.07,.055,.045)) for o in(-.18,0,.18)]
    g.box('trim',-.95,y-.22,.40,.95,y+.22,.68,col)
def coupler(g,L,z=.86):
    for s in(1,-1): g.box('trim',-.10,min(s*(L/2-.3),s*(L/2+.42)),z-.12,.10,max(s*(L/2-.3),s*(L/2+.42)),z+.10,(.10,.07,.055)); g.box('trim',-.16,min(s*(L/2+.30),s*(L/2+.46)),z-.16,.16,max(s*(L/2+.30),s*(L/2+.46)),z+.14,(.09,.065,.05)); g.tube('black',[(.35,s*(L/2-.05),z-.05),(.32,s*(L/2+.25),z-.35),(.25,s*(L/2+.45),z-.42)],.025,5,BLK)
def ladder(g,x,y,z0,z1,axis='y',w=.42,col=(.10,.08,.07)):
    for z in np.arange(z0,z1,.36):
        (g.box('trim',x-.02,y,z,x+.02,y+w,z+.03,col) if axis=='y' else g.box('trim',x,y-.02,z,x+w,y+.02,z+.03,col))
if want('coach'):
    L=25.6; g=G(); h=1.52; zf=1.0
    prof=[(h-.03,zf)]
    for i in range(9): z=1.06+i*.10; prof+=[(h,z),(h,z+.06),(h-.022,z+.07),(h-.022,z+.09)]
    prof+=[(h,1.98),(h,3.02),(h-.01,3.10)]; 
    for i in range(3): z=3.12+i*.10; prof+=[(h-.01-i*.02,z),(h-.012-i*.02,z+.06),(h-.034-i*.02,z+.07)]
    prof+=[(h-.12,3.55),(h-.34,3.80),(h-.70,3.98),(h-1.1,4.06),(0,4.08)]
    for sx in(1,-1):
        for a,b in zip(prof,prof[1:]): k=1-.35*max(0,1-(a[1]-1)/.7)-.15*(a[1]>3.6); q=[(sx*a[0],-L/2,a[1]),(sx*a[0],L/2,a[1]),(sx*b[0],L/2,b[1]),(sx*b[0],-L/2,b[1])]; g.poly('train',q[::sx],tuple(c*k for c in STL))
        # window band
        X=sx*(h+.004); e=lambda y0,z0,y1,z1,m,c,o=.0:g.poly(m,[(X+sx*o,y0,z0),(X+sx*o,y1,z0),(X+sx*o,y1,z1),(X+sx*o,y0,z1)][::sx],c)
        e(-L/2+1.9,1.30,L/2-1.9,1.40,'train',(.05,.075,.12),.006); e(-L/2+1.9,1.42,L/2-1.9,1.45,'train',(.24,.05,.045),.006)
        for i in range(17): y=-L/2+2.75+i*1.255; e(y-.52,2.02,y+.52,2.90,'black',(.03,.03,.032),.006); e(y-.46,2.08,y+.46,2.84,'trainglass',(1,1,1),.012)
        for y in(-L/2+.55,L/2-1.5): e(y,1.02,y+.95,3.06,'train',(.36,.37,.375),.010); e(y+.03,1.05,y+.92,3.02,'black',(.03,.03,.03),.006); e(y+.05,1.07,y+.90,3.0,'train',(.34,.35,.355),.013); e(y+.26,2.05,y+.69,2.80,'trainglass',(1,1,1),.016); e(y-.02,.98,y+.97,1.02,'trim',(.45,.36,.05),.03); g.tube('metal',[(sx*(h+.05),y-.08,1.25),(sx*(h+.05),y-.08,2.1)],.014,5,(.45,.45,.45)); [g.box('metal',min(sx*(h-.35),sx*(h+.02)),y+.08,z,max(sx*(h-.35),sx*(h+.02)),y+.87,z+.03,(.2,.2,.2)) for z in(.38,.70)]
        g.text
    for sy in(1,-1):
        y=sy*L/2; pts=[(sx*a,y,b) for a,b in((h-.03,zf),(h,1.1),(h,3.1),(h-.12,3.55),(h-.34,3.80),(h-.70,3.98),(0,4.08)) for sx in(1,)]; pts=pts+[(-x,yy,z) for x,yy,z in pts[:-1][::-1]]; g.poly('train',pts if sy<0 else pts[::-1],(.30,.305,.31)); g.box('black',-.55,min(y,y+sy*.24),1.05,.55,max(y,y+sy*.24),3.25,(.03,.03,.03)); [g.box('taillight',x-.06,min(y,y+sy*.03),3.45,x+.06,max(y,y+sy*.03),3.55) for x in(-1.1,1.1)]
    for y0,y1,z0,w in((-5.2,-2.0,.42,1.25),(-1.6,1.2,.5,1.2),(1.7,5.4,.40,1.25),(6.0,6.9,.55,1.1),(-6.9,-5.8,.55,1.1)): g.box('trim',-w,y0,z0,w,y1,zf,(.07,.068,.065))
    g.box('trim',-1.1,-L/2+.5,.82,1.1,L/2-.5,zf+.01,(.05,.05,.05)); [g.box('train',-.9,y-1.4,4.03,.9,y+1.4,4.18,(.32,.325,.33)) for y in(-7.5,7.5)]; [bogie(g,y,2.6) for y in(-8.9,8.9)]; coupler(g,L); g.objects('coach')
    f=G(); f.box('train',-h,-L/2,1.0,h,L/2,3.6,tuple(q*.85 for q in STL)); f.box('train',-1.1,-L/2,3.6,1.1,L/2,4.06,(.30,.31,.32)); f.box('trim',-1.1,-L/2+.8,.3,1.1,L/2-.8,1.0,(.05,.047,.045)); [f.poly('trainglass',[(sx*(h+.01),-10.3,2.08),(sx*(h+.01),10.3,2.08),(sx*(h+.01),10.3,2.84),(sx*(h+.01),-10.3,2.84)][::sx],(1,1,1)) for sx in(1,-1)]; f.objects('coachL')
    # inside: floor 1.28, two and two seats
    g=G(); fl=1.28; w=1.42; g.box('trim',-w,-10.8,fl-.05,w,10.8,fl,(.075,.08,.095)); g.poly('trim',[(-w,-10.8,3.62),(-w,10.8,3.62),(w,10.8,3.62),(w,-10.8,3.62)],(.48,.48,.47)); [g.box('headlight',x-.06,-10.5,3.57,x+.06,10.5,3.60,(.9,.9,.85)) for x in(-.35,.35)]; C=(.27,.265,.25)
    for sx in(1,-1):
        X=sorted((sx*w,sx*(w+.07))); e=-10.8
        for i in range(17):
            y=-L/2+2.75+i*1.255; g.box('trim',X[0],e,fl,X[1],y-.46,3.62,C); g.box('trim',X[0],y-.46,fl,X[1],y+.46,2.08,C); g.box('trim',X[0],y-.46,2.84,X[1],y+.46,3.62,C); e=y+.46; g.box('cloth',min(sx*(w-.03),sx*w),y+.47,2.02,max(sx*(w-.03),sx*w),y+.62,2.9,(.10,.13,.17))
            seatrow(g,sx*.86,y-.05,fl,1.04,(.06,.085,.12),(.09,.09,.095),.74)
        g.box('trim',X[0],e,fl,X[1],10.8,3.62,C); g.box('trim',min(sx*.82,sx*w),-10.6,3.05,max(sx*.82,sx*w),10.6,3.09,(.33,.33,.32)); g.tube('metal',[(sx*.82,-10.6,3.12),(sx*.82,10.6,3.12)],.018,5,(.45,.45,.45))
    for sy in(1,-1): Y=sorted((sy*10.8,sy*10.86)); g.box('trim',-w,Y[0],fl,-.42,Y[1],3.62,(.34,.335,.32)); g.box('trim',.42,Y[0],fl,w,Y[1],3.62,(.34,.335,.32)); g.box('trim',-.42,Y[0],3.3,.42,Y[1],3.62,(.34,.335,.32)); g.box('metal',-.42,Y[0],fl,.42,Y[1],3.3,(.30,.31,.32))
    g.objects('coachin')
if want('engine'):
    # passenger engine: slanted nose, slab sides
    L,W=20.6,3.0; SLT=(.075,.095,.115); LT=(.36,.37,.375)
    lv=[(.95,.03),(1.0,0),(1.6,0),(2.2,0),(3.0,0),(3.45,.015),(3.75,.09),(3.95,.24),(4.08,.55)]; P=plan(L,W,lv,.42,.12,lambda z:(max(0,z-2.05)*.80+max(0,2.05-z)*.10),.16,6,12)
    c=Shell('engine',P,'train',lambda v:tuple(np.array(SLT if v[2]>1.55 or v[1]>8.2 else LT)*(1-.3*max(0,1-(v[2]-.95)/.5)))); sk=c.sk; g=c.g
    for sx in(1,-1):
        c.ribbon('train',[side(sk,sx,y,1.95) for y in LS(-10.1,8.6,16)],.34,LT,.006); c.ribbon('train',[side(sk,sx,y,1.72) for y in LS(-10.1,8.6,16)],.05,(.24,.05,.045),.008)
        spatch(c,'black',sx,7.0,7.75,2.50,3.20,BLK,.008); spatch(c,'trainglass',sx,7.06,7.69,2.56,3.14,(1,1,1),.013); spatch(c,'train',sx,6.05,6.72,1.05,3.15,tuple(q*1.25 for q in SLT),.008); c.ribbon('black',[side(sk,sx,y,z) for y,z in((6.05,1.05),(6.05,3.15),(6.72,3.15),(6.72,1.05))],.012,BLK,.012)
        for y0,y1,z0,z1 in((-9.6,-7.2,2.35,3.35),(-6.6,-4.6,2.45,3.35),(-1.2,.8,2.45,3.35),(1.4,3.4,2.45,3.35)):
            spatch(c,'black',sx,y0,y1,z0,z1,(.028,.028,.03),.007); [c.ribbon('black',[side(sk,sx,y,z) for y in(y0+.04,(y0+y1)/2,y1-.04)],.03,(.07,.07,.073),.016) for z in LS(z0+.08,z1-.08,8)]
        [c.ribbon('black',[side(sk,sx,y,z) for z in LS(1.02,3.4,6)],.012,(.03,.03,.03),.005) for y in(-7.0,-4.3,-1.5,1.1,3.7,5.6)]
        fpatch(c,'black',1,*sorted((sx*.06,sx*1.16)),2.62,3.42,BLK,.010,5,7); fpatch(c,'trainglass',1,*sorted((sx*.11,sx*1.10)),2.68,3.36,(1,1,1),.018,5,7); fdisc(c,'headlight',1,sx*.62,1.72,.13,(1,1,1),.02); fdisc(c,'headlight',1,sx*.90,1.72,.10,(.8,.8,.8),.02); fdisc(c,'taillight',1,sx*1.15,1.72,.07,(.8,.8,.8),.02); g.tube('metal',[(sx*1.54,6.9,1.2),(sx*1.54,6.9,2.5)],.018,5,(.4,.4,.4)); [g.box('trim',min(sx*1.2,sx*1.5),6.1,z,max(sx*1.2,sx*1.5),6.7,z+.03,(.15,.15,.15)) for z in(.35,.65)]
    fdisc(c,'headlight',1,-.09,3.60,.08,(1,1,1),.02); fdisc(c,'headlight',1,.09,3.60,.08,(1,1,1),.02); g.poly('trim',[(-1.25,10.42,.95),(1.25,10.42,.95),(1.05,10.62,.28),(-1.05,10.62,.28)][::-1],(.05,.05,.05)); g.box('trim',-1.25,9.6,.55,1.25,10.40,.96,(.05,.05,.05)); g.box('trim',-1.35,-10.0,.72,1.35,9.7,.98,(.05,.048,.045)); g.box('trim',-1.38,-2.6,.30,1.38,2.6,.80,(.07,.068,.065)); [g.cyl('black',0,y,4.05,.55,.14,16,(.05,.05,.05)) for y in(-8.4,-5.9)]; g.box('black',-.35,-2.4,4.05,.35,-1.4,4.22,(.04,.04,.04)); [g.cyl('metal',x,5.6,4.08,.04,.26,6,(.3,.3,.3)) for x in(-.15,.05,.2)]; [bogie(g,y,2.75,.50) for y in(-6.9,6.9)]; coupler(g,L-.2); c.flush()
    f=G(); f.box('train',-1.5,-10.3,.95,1.5,8.9,3.6,SLT); f.box('train',-1.0,-10.2,3.6,1.0,7.8,4.06,SLT); f.poly('trainglass',[(-1.2,9.3,2.6),(1.2,9.3,2.6),(1.05,8.7,3.45),(-1.05,8.7,3.45)][::-1],(1,1,1)); f.box('train',-1.3,8.9,.95,1.3,10.25,2.4,SLT); f.poly('train',[(-1.3,10.25,2.4),(1.3,10.25,2.4),(1.2,8.8,3.55),(-1.2,8.8,3.55)][::-1],SLT); [f.poly('train',[(sx*1.51,-10,1.78),(sx*1.51,8.6,1.78),(sx*1.51,8.6,2.12),(sx*1.51,-10,2.12)][::sx],LT) for sx in(1,-1)]; [f.poly('train',[(sx*1.3,8.9,2.4),(sx*1.3,10.25,2.4),(sx*1.2,8.8,3.55)][::sx],SLT) for sx in(1,-1)]; f.box('trim',-1.2,-9.6,.25,1.2,9.8,.96,(.05,.05,.05)); f.objects('engineL')
    # freight engine: a road switcher, long hood and short nose
    L=18.2; g=G(); BL=(.045,.062,.080); YL=(.30,.225,.055); d=lambda q,k:tuple(c*k for c in q)
    g.box('trim',-1.5,-9.0,1.32,1.5,9.0,1.50,(.07,.068,.065)); g.box('trim',-1.52,-8.4,1.10,1.52,8.4,1.34,YL); g.box('trim',-1.35,-2.7,.32,1.35,2.7,1.10,(.06,.058,.055)); g.box('trim',-1.36,-1.0,.55,1.36,.9,1.02,(.09,.085,.08))
    def hoodp(y0,y1,w,z1,col):
        pr=[(w,1.5),(w,z1-.28),(w-.10,z1-.09),(w-.30,z1),(0,z1+.03)]; [g.poly('trim',[(sx*a[0],y0,a[1]),(sx*a[0],y1,a[1]),(sx*b[0],y1,b[1]),(sx*b[0],y0,b[1])][::sx],d(col,.8 if a[1]<1.6 else .9 if b[1]>z1-.1 else 1)) for sx in(1,-1) for a,b in zip(pr,pr[1:])]; pp=[(a,z) for a,z in pr]+[(-a,z) for a,z in pr[:-1][::-1]]; g.poly('trim',[(a,y0,z) for a,z in pp],col); g.poly('trim',[(a,y1,z) for a,z in pp][::-1],col)
    hoodp(-8.3,3.4,.88,3.92,BL); hoodp(5.6,8.2,.88,2.72,BL); pr=[(1.5,1.5),(1.5,3.72),(1.15,4.12),(0,4.22)]
    for sx in(1,-1): [g.poly('trim',[(sx*a[0],3.4,a[1]),(sx*a[0],5.6,a[1]),(sx*b[0],5.6,b[1]),(sx*b[0],3.4,b[1])][::sx],BL) for a,b in zip(pr,pr[1:])]
    pp=pr+[(-a,z) for a,z in pr[:-1][::-1]]; g.poly('trim',[(a,3.4,z) for a,z in pp],BL); g.poly('trim',[(a,5.6,z) for a,z in pp][::-1],BL); gl=(1,1,1)
    for sx in(1,-1):
        for y0 in(3.65,4.65): g.poly('black',[(sx*1.505,y0-.04,2.68),(sx*1.505,y0+.76,2.68),(sx*1.505,y0+.76,3.44),(sx*1.505,y0-.04,3.44)][::sx],BLK); g.poly('trainglass',[(sx*1.512,y0,2.72),(sx*1.512,y0+.72,2.72),(sx*1.512,y0+.72,3.40),(sx*1.512,y0,3.40)][::sx],gl)
        for y,s_ in((5.61,-1),(3.39,1)): g.poly('trainglass',[(sx*.98,y,2.85),(sx*1.40,y,2.85),(sx*1.34,y,3.62),(sx*.98,y,3.62)][::-sx*(-s_)] ,gl)
        g.poly('trainglass',[(sx*.08,5.61,2.95),(sx*.84,5.61,2.95),(sx*.84,5.61,3.62),(sx*.08,5.61,3.62)][::-sx],gl)
        for i,y in enumerate(np.arange(-7.9,3.0,.92)): g.poly('trim',[(sx*.886,y,1.62),(sx*.886,y+.84,1.62),(sx*.886,y+.84,3.45),(sx*.886,y,3.45)][::sx],d(jit(BL,.12),1.05)); g.box('metal',min(sx*.88,sx*.92),y+.72,2.5,max(sx*.88,sx*.92),y+.76,2.62,(.2,.2,.2))
        g.poly('black',[(sx*.895,-8.1,2.5),(sx*.895,-5.9,2.5),(sx*.895,-5.9,3.6),(sx*.895,-8.1,3.6)][::sx],(.03,.03,.03)); [g.box('trim',min(sx*.89,sx*.91),-8.1,z,max(sx*.89,sx*.91),-5.9,z+.03,(.08,.09,.10)) for z in LS(2.55,3.5,9)]
        X=sx*1.44; hr=(.50,.40,.12); [g.tube('metal',[(X,y,1.5),(X,y,2.55)],.018,5,hr) for y in np.arange(-8.6,3.2,1.6)]; g.tube('metal',[(X,-8.6,2.55),(X,3.3,2.55)],.018,5,hr); [g.tube('metal',[(X,y,1.5),(X,y,2.5),(X,y+.0,2.5)],.018,5,hr) for y in(6.2,7.6,8.7)]; g.tube('metal',[(X,5.7,2.5),(X,8.7,2.5)],.018,5,hr)
        for sy in(1,-1):
            for z in(.42,.72,1.02): g.box('trim',min(sx*1.0,sx*1.5),sy*8.75-.22,z,max(sx*1.0,sx*1.5),sy*8.75+.22,z+.03,(.12,.12,.12))
        g.tube('metal',[(sx*1.45,8.95,1.5),(sx*1.45,8.95,2.5),(sx*.35,8.95,2.5),(sx*.35,8.95,1.5)],.018,5,hr); g.tube('metal',[(sx*1.45,-8.95,1.5),(sx*1.45,-8.95,2.5),(sx*.35,-8.95,2.5),(sx*.35,-8.95,1.5)],.018,5,hr); [g.cyl('headlight',0,0,0,.001,.001,3) for _ in()]
    for sy,zz,yy in((1,3.88,5.62),(-1,3.62,-8.34)):
        g.box('black',-.24,min(yy,yy+sy*.06),zz-.13,.24,max(yy,yy+sy*.06),zz+.13,BLK); [g.box('headlight',x-.085,min(yy+sy*.05,yy+sy*.08),zz-.085,x+.085,max(yy+sy*.05,yy+sy*.08),zz+.085,(.95,.95,.9)) for x in(-.11,.11)]
    for sy in(1,-1): Y=sy*9.0; g.poly('trim',[(-1.5,Y,.95),(1.5,Y,.95),(1.5,Y,1.5),(-1.5,Y,1.5)][::1 if sy<0 else -1],YL); g.poly('trim',[(-1.3,Y+sy*.02,.95),(1.3,Y+sy*.02,.95),(1.1,Y+sy*.35,.22),(-1.1,Y+sy*.35,.22)][::1 if sy<0 else -1],(.06,.06,.06)); [g.box('headlight',x-.07,min(Y,Y+sy*.05),1.28,x+.07,max(Y,Y+sy*.05),1.42,(.8,.8,.8)) for x in(-1.1,1.1)]
    [g.cyl('black',0,y,3.93,.48,.16,14,(.06,.06,.06)) for y in(-7.4,-6.2,-2.0)]; g.box('black',-.3,-.6,3.93,.3,.4,4.12,(.04,.04,.04)); g.box('trim',-.25,4.3,4.2,.25,4.8,4.4,(.2,.2,.2)); [g.cyl('metal',x,4.0,4.2,.035,.25,6,(.3,.3,.3)) for x in(-.2,0,.2)]; g.text('trim','4127',0,0,0,.001,(0,0,0),OSW,.0) if 0 else None
    for sx in(1,-1): g.push(sx*1.505,4.55,0,sx*math.pi/2); g.text('trim','4127',0,-.004,2.25,.42,(.50,.48,.40),OSW,.001); g.pop()
    [bogie(g,y,2.75,.50) for y in(-5.6,5.6)]; coupler(g,L); g.objects('hood')
    f=G(); f.box('trim',-1.5,-9,1.1,1.5,9,1.5,d(YL,.7)); f.box('trim',-.88,-8.3,1.5,.88,3.4,3.92,BL); f.box('trim',-1.5,3.4,1.5,1.5,5.6,4.15,BL); f.box('trim',-.88,5.6,1.5,.88,8.2,2.72,BL); f.box('trim',-1.3,-8.6,.25,1.3,8.6,1.1,(.05,.05,.05)); f.poly('trim',[(-1.4,5.61,2.9),(1.4,5.61,2.9),(1.4,5.61,3.6),(-1.4,5.61,3.6)][::-1],BLK); [f.poly('trim',[(sx*1.51,3.65,2.7),(sx*1.51,5.4,2.7),(sx*1.51,5.4,3.4),(sx*1.51,3.65,3.4)][::sx],BLK) for sx in(1,-1)]; f.objects('hoodL')
def lowbox(name,x,y0,y1,z0,z1,col,extra=None): f=G(); f.box('trim',-x,y0,z0,x,y1,z1,col); f.box('trim',-1.1,y0+.4,.25,1.1,y1-.4,z0,(.045,.042,.04)); extra and extra(f); f.objects(name)
GF=lambda c,z,z0,h_:tuple(np.array(c)*(1-.35*max(0,1-(z-z0)/h_)))
if want('freight'):
    # box car (white so that instances can be tinted)
    L=15.6; g=G(); w=1.48; z0,z1=1.08,4.25; Cw=(.62,.61,.60)
    for sx in(1,-1):
        n=26
        for i in range(n):
            y=-L/2+.12+i*(L-.24)/n; dy=(L-.24)/n
            if abs(y+dy/2)<1.6: continue
            c0=jit(Cw,.05)
            for a,b in((0,.55),(.55,1)): zz=[z0+(z1-z0)*a*.35,z0+(z1-z0)*.35*b] if 0 else (z0,z0+.9) if a==0 else (z0+.9,z1); g.poly('trim',[(sx*w,y+.06,zz[0]),(sx*w,y+dy,zz[0]),(sx*w,y+dy,zz[1]),(sx*w,y+.06,zz[1])][::sx],tuple(q*(.72 if a==0 else 1) for q in c0))
            g.box('trim',min(sx*(w-.02),sx*(w+.045)),y-.03,z0,max(sx*(w-.02),sx*(w+.045)),y+.06,z1,tuple(q*.9 for q in c0),skip='td')
        X=sorted((sx*(w-.01),sx*(w+.06))); g.box('trim',X[0],-1.55,z0+.05,X[1],1.55,z1-.10,(.50,.49,.48)); [g.box('trim',min(sx*(w+.05),sx*(w+.085)),-1.5,z,max(sx*(w+.05),sx*(w+.085)),1.5,z+.07,(.45,.44,.43)) for z in LS(z0+.25,z1-.45,6)]; [g.tube('metal',[(sx*(w+.10),y,z0+.1),(sx*(w+.10),y,z1-.15)],.02,5,(.25,.24,.23)) for y in(-.35,.35)]
        g.box('trim',X[0]-.02,-L/2,z0-.14,X[1],L/2,z0+.03,(.40,.39,.38)); g.box('trim',X[0]-.02,-L/2,z1-.06,X[1]-.02,L/2,z1+.05,(.45,.44,.43)); [ladder(g,sx*(w+.07),y,1.3,4.1) for y in(-L/2+.1,L/2-.52)]
        g.push(sx*(w+.052),-sx*4.6,0,sx*math.pi/2); g.text('trim','YPMX',0,-.0,2.9,.42,(.40,.39,.38),OSW,.001); g.text('trim','480216',0,-.0,2.42,.38,(.40,.39,.38),OSW,.001); g.pop()
    g.poly('trim',[(-w,-L/2,z1),(w,-L/2,z1),(0,-L/2,z1+.18)],Cw); [g.poly('trim',[(sx*(w+.03),-L/2,z1+.02),(sx*(w+.03),L/2,z1+.02),(0,L/2,z1+.20),(0,-L/2,z1+.20)][::sx],(.36,.35,.34)) for sx in(1,-1)]; [g.box('trim',-w-.02,y-.03,z1+.02,w+.02,y+.03,z1+.21,(.33,.32,.31)) for y in LS(-L/2+.3,L/2-.3,13)]
    for sy in(1,-1): Y=sy*L/2; g.box('trim',-w,min(Y,Y-sy*.10),z0,w,max(Y,Y-sy*.10),z1+.02,(.55,.54,.53)); [g.box('trim',-w+.05,min(Y,Y+sy*.05),z,w-.05,max(Y,Y+sy*.05),z+.12,(.50,.49,.48)) for z in LS(z0+.2,z1-.35,8)]; ladder(g,-w+.08 if sy>0 else w-.5,Y+sy*.08,1.3,4.1,'x')
    g.box('trim',-.35,-L/2+.2,.72,.35,L/2-.2,z0,(.08,.07,.06)); [bogie(g,y,1.75,.42) for y in(-5.6,5.6)]; coupler(g,L); g.objects('boxcar'); lowbox('boxcarL',1.5,-L/2,L/2,1.0,4.38,(.52,.51,.50))
    # covered hopper
    L=16.6; g=G(); prof=[(1.10,1.62),(1.50,2.05),(1.54,2.9),(1.50,3.65),(1.28,4.05),(.62,4.30),(0,4.34)]; Cw=(.56,.55,.52); Y0,Y1=-6.9,6.9
    for sx in(1,-1):
        for i in range(12):
            y=Y0+i*(Y1-Y0)/12; dy=(Y1-Y0)/12; c0=jit(Cw,.05); [g.poly('trim',[(sx*a[0],y,a[1]),(sx*a[0],y+dy,a[1]),(sx*b[0],y+dy,b[1]),(sx*b[0],y,b[1])][::sx],tuple(q*(.70 if a[1]<2 else .92 if a[1]<2.5 else 1) for q in c0)) for a,b in zip(prof,prof[1:])]
            [g.poly('trim',[(sx*(a[0]+.06),y-.05,a[1]),(sx*(a[0]+.06),y+.05,a[1]),(sx*(b[0]+.06),y+.05,b[1]),(sx*(b[0]+.06),y-.05,b[1])][::sx],tuple(q*.86 for q in c0)) for a,b in list(zip(prof,prof[1:]))[:4]]
        g.box('trim',min(sx*1.34,sx*1.54),-L/2+.2,1.30,max(sx*1.34,sx*1.54),L/2-.2,1.62,(.42,.41,.39)); [ladder(g,sx*1.55,y,.6,4.0) for y in(-L/2+.6,L/2-1.0)]; [g.tube('trim',[(sx*1.45,sy*7.9,1.5),(sx*1.15,sy*7.0,3.8)],.05,4,(.40,.39,.37)) for sy in(1,-1)]
        g.push(sx*1.548,-sx*3.4,0,sx*math.pi/2); g.text('trim','HRCX 30417',0,-.02,2.85,.36,(.10,.10,.10),OSW,.001); g.pop()
    for sy in(1,-1): Y=sy*6.9; pp=[(a,z) for a,z in prof]+[(-a,z) for a,z in prof[:-1][::-1]]; g.poly('trim',[(a,Y,z) for a,z in pp][::1 if sy<0 else -1],(.42,.41,.39)); g.poly('trim',[(-1.1,Y,1.62),(1.1,Y,1.62),(.9,Y+sy*1.1,1.45),(-.9,Y+sy*1.1,1.45)][::1 if sy<0 else -1],(.35,.34,.32))
    for y in(-4.6,-1.55,1.55,4.6): [g.poly('trim',q,(.30,.29,.27)) for q in ([(-1.1,y-1.4,1.62),(-.3,y-.35,.62),(-.3,y+.35,.62),(-1.1,y+1.4,1.62)][::-1],[(1.1,y-1.4,1.62),(.3,y-.35,.62),(.3,y+.35,.62),(1.1,y+1.4,1.62)],[(-1.1,y-1.4,1.62),(1.1,y-1.4,1.62),(.3,y-.35,.62),(-.3,y-.35,.62)][::-1],[(-1.1,y+1.4,1.62),(1.1,y+1.4,1.62),(.3,y+.35,.62),(-.3,y+.35,.62)])]
    g.box('trim',-.35,-6.6,4.32,.35,6.6,4.42,(.40,.39,.37)); [g.box('metal',min(sx*.5,sx*.95),-7.2,4.38,max(sx*.5,sx*.95),7.2,4.41,(.30,.29,.28)) for sx in(1,-1)]; g.box('trim',-.35,-L/2+.1,.85,.35,L/2-.1,1.3,(.10,.09,.08)); [bogie(g,y,1.75,.42) for y in(-6.5,6.5)]; coupler(g,L); g.objects('hopper'); lowbox('hopperL',1.5,-6.9,6.9,1.5,4.3,(.48,.47,.45))
    # tank car
    L=16.2; g=G(); g.pushm(np.array([[1,0,0,0],[0,0,-1,0],[0,1,0,2.72],[0,0,0,1.]])); pf=[(0,-7.6),(.6,-7.52),(1.1,-7.3),(1.40,-6.95),(1.46,-6.6)]+[(1.46,z) for z in LS(-4.4,4.4,5)]+[(1.46,6.6),(1.40,6.95),(1.1,7.3),(.6,7.52),(0,7.6)]
    P=[[(r_*math.cos(a),r_*math.sin(a),z) for a in LS(0,2*math.pi,25)[:-1]] for r_,z in pf]; C=[[tuple(np.array((.50,.49,.47))*(1-.38*max(0,-math.sin(a))-.10*(abs(math.cos(a))>.6))) for a in LS(0,2*math.pi,25)[:-1]] for _ in pf]; C=[r_+[r_[0]] for r_ in C]; g.grid('trim',P,C,cv=True); [g.lathe('trim',[(1.468,z-.03),(1.475,z),(1.468,z+.03)],24,(.38,.37,.35)) for z in(-6.6,-4.4,-2.2,0,2.2,4.4,6.6)]; g.pop()
    g.cyl('trim',0,0,4.12,.42,.34,14,(.40,.39,.37)); g.box('metal',-1.0,-1.6,4.18,1.0,1.6,4.21,(.28,.27,.26)); [g.tube('metal',[(sx*1.0,-1.6,4.2),(sx*1.0,-1.6,5.0),(sx*1.0,1.6,5.0),(sx*1.0,1.6,4.2)],.02,5,(.34,.33,.31)) for sx in(1,-1)]; [ladder(g,sx*1.52,-.2,1.2,4.2) for sx in(1,-1)]
    for sy in(1,-1): g.box('trim',-1.45,min(sy*5.4,sy*8.0),1.0,1.45,max(sy*5.4,sy*8.0),1.16,(.12,.11,.10)); g.box('trim',-1.0,min(sy*6.0,sy*6.6),1.1,1.0,max(sy*6.0,sy*6.6),1.7,(.12,.11,.10)); g.tube('metal',[(-1.4,sy*7.95,1.1),(-1.4,sy*7.95,2.2),(1.4,sy*7.95,2.2),(1.4,sy*7.95,1.1)],.02,5,(.34,.33,.31))
    for sx in(1,-1): g.push(sx*1.48,-sx*4.2,0,sx*math.pi/2); g.text('trim','TNKX 7718',0,-.0,2.85,.32,(.06,.06,.06),OSW,.001); g.pop()
    [bogie(g,y,1.75,.42) for y in(-6.2,6.2)]; coupler(g,L); g.objects('tanker'); f=G(); f.pushm(np.array([[1,0,0,0],[0,0,-1,0],[0,1,0,2.72],[0,0,0,1.]])); f.lathe('trim',[(0,-7.5),(1.46,-6.9),(1.46,6.9),(0,7.5)],10,(.44,.43,.41)); f.pop(); f.box('trim',-1.1,-7.9,.25,1.1,7.9,1.1,(.05,.047,.045)); f.cyl('trim',0,0,4.1,.4,.3,8,(.36,.35,.34)); f.objects('tankerL')
    # gondola with scrap
    L=16.4; g=G(); w=1.45; z0,z1=1.1,2.75; Cw=(.50,.48,.46)
    for sx in(1,-1):
        for i in range(14): y=-L/2+.1+i*(L-.2)/14; dy=(L-.2)/14; g.poly('trim',[(sx*w,y,z0),(sx*w,y+dy,z0),(sx*w,y+dy,z1),(sx*w,y,z1)][::sx],jit(Cw,.10)); g.poly('trim',[(sx*(w-.05),y,z0),(sx*(w-.05),y+dy,z0),(sx*(w-.05),y+dy,z1),(sx*(w-.05),y,z1)][::-sx],RST); g.box('trim',min(sx*w,sx*(w+.12)),y-.05,z0-.1,max(sx*w,sx*(w+.12)),y+.05,z1,jit((.44,.42,.40),.08))
        g.box('trim',min(sx*(w-.08),sx*(w+.13)),-L/2,z1-.10,max(sx*(w-.08),sx*(w+.13)),L/2,z1+.04,(.42,.40,.38)); g.box('trim',min(sx*(w-.08),sx*(w+.10)),-L/2,z0-.14,max(sx*(w-.08),sx*(w+.10)),L/2,z0+.04,(.36,.34,.32))
    for sy in(1,-1): g.box('trim',-w,sy*L/2-.05,z0,w,sy*L/2+.05,z1,(.42,.40,.38))
    g.box('trim',-w,-L/2,z0-.05,w,L/2,z0+.05,RST); hh=[[2.15+.35*math.sin(i*.9)*math.cos(j*1.1)+Rr.uniform(-.22,.22) for j in range(8)] for i in range(34)]; g.grid('trim',[[(x,y,hh[i][j]) for j,x in enumerate(LS(-w+.05,w-.05,8))] for i,y in enumerate(LS(-L/2+.1,L/2-.1,34))],[[tuple(np.array(RST)*Rr.uniform(.5,1.7)) for j in range(8)] for i in range(34)],smooth=False,flip=True); g.box('trim',-.35,-L/2+.2,.75,.35,L/2-.2,z0,(.08,.07,.06)); [bogie(g,y,1.75,.42) for y in(-5.9,5.9)]; coupler(g,L); g.objects('gondola'); lowbox('gondolaL',1.5,-L/2,L/2,1.0,2.75,(.42,.40,.38),lambda f:f.poly('trim',[(-1.4,-8.1,2.77),(1.4,-8.1,2.77),(1.4,8.1,2.77),(-1.4,8.1,2.77)],RST))
if want('cross'):
    # crossing mast. The driver looks along +y and sees the -y side; the arm reaches to the left (-x).
    g=G(); al=(.42,.43,.43); g.cyl('concrete',0,0,-.3,.42,.38,12,(.8,.8,.8)); g.cyl('metal',0,0,.08,.065,4.25,10,al); g.box('metal',-.16,-.20,.10,.16,.22,.34,(.30,.31,.31)); g.box('metal',-.24,.10,.72,.24,.52,1.36,(.40,.41,.41)); g.cyl('metal',0,0,4.33,.10,.06,10,al); g.lathe('metal',[(.02,4.40),(.16,4.41),(.17,4.46),(.10,4.52),(.0,4.54)],12,(.36,.36,.35))
    for a,t in((.785,'RAILROAD'),(-.785,'CROSSING')):
        M=np.array([[math.cos(a),0,math.sin(a),0],[0,1,0,-.085-.012*(a>0)],[-math.sin(a),0,math.cos(a),3.72],[0,0,0,1.]]); g.pushm(M); g.box('trim',-.61,-.008,-.115,.61,.008,.115,(.60,.60,.58)); g.text('trim',t[:4],-.34,-.011,0,.15,(.03,.03,.03),OSW,.0005) ; g.text('trim',t[4:],.34,-.011,0,.15,(.03,.03,.03),OSW,.0005); g.pop()
    g.box('metal',-.62,-.05,2.70,.62,.03,2.78,(.10,.10,.10))
    for x in(-.40,.40):
        g.pushm(np.array([[1,0,0,x],[0,0,-1,0],[0,1,0,2.74],[0,0,0,1.]])); g.lathe('black',[(.0,.10),(.255,.10),(.255,.115),(.0,.115)],20,(.02,.02,.02)); g.lathe('black',[(.12,.115),(.125,.20)],12,(.02,.02,.02)); g.cyl('black',0,0,-.12,.125,.22,12,(.025,.025,.025)); g.lathe('black',[(.255,-.115),(.0,-.115)],20,(.02,.02,.02)); g.pop(); g.grid('black',[[(x+.15*math.cos(a),-.115-y,2.74+.15*math.sin(a)) for y in(0,.20)] for a in LS(.2,math.pi-.2,8)],(.03,.03,.03)); g.grid('black',[[(x+.15*math.cos(a),-.115-y,2.74+.15*math.sin(a)) for y in(0,.20)] for a in LS(.2,math.pi-.2,8)],(.03,.03,.03),flip=True)
    g.objects('rrmast')
    for n,x in(('rrlampL',-.40),('rrlampR',.40)):
        g=G(); g.poly('siglight',[(x+.115*math.cos(a),-.122,2.74+.115*math.sin(a)) for a in LS(0,6.283,15)[:-1]]); g.poly('siglight',[(x+.115*math.cos(a),.122,2.74+.115*math.sin(a)) for a in LS(0,6.283,15)[:-1]][::-1]); g.objects(n)
    g=G(); g.box('metal',-.30,-.09,-.10,1.05,.09,.10,(.28,.28,.28)); g.box('metal',.75,-.12,-.22,1.10,.12,.12,(.14,.14,.14)); n=10
    for i in range(n): x0,x1=-.3-i*.57,-.3-(i+1)*.57; t=.075-.003*i; g.box('trim',x1,-.018,-t,x0,.018,t,(.60,.60,.58) if i%2 else (.40,.035,.03)) # red and white bands
    g.objects('rrarm'); g=G(); [g.box('siglight',x-.05,-.05,.07,x+.05,.05,.17) for x in(-2.0,-3.9,-5.85)]; g.objects('rrarmlamp')
    g=G(); g.box('metal',-.95,-.65,.12,.95,.65,2.25,(.40,.41,.41)); g.box('concrete',-1.05,-.75,-.3,1.05,.75,.12,(.8,.8,.8)); g.poly('metal',[(-1.02,-.72,2.25),(1.02,-.72,2.25),(1.02,.72,2.36),(-1.02,.72,2.36)],(.36,.37,.37)); g.box('metal',-.42,-.665,.25,.42,-.645,2.1,(.36,.37,.37)); g.box('metal',.30,-.70,1.1,.34,-.66,1.35,(.15,.15,.15)); g.objects('rrbox')
    g=G(); g.cyl('metal',0,0,-.2,.03,2.75,8,(.22,.23,.23)); g.box('trim',-.22,-.012,1.92,.22,.012,2.48,(.09,.20,.17)); g.box('trim',-.19,-.016,2.28,.19,.016,2.45,(.60,.60,.58)); g.text('trim','BUS',0,-.018,2.36,.14,(.07,.17,.14),OSW,.0005); g.push(0,0,0,math.pi); g.text('trim','BUS',0,-.018,2.36,.14,(.07,.17,.14),OSW,.0005); g.pop(); g.text('trim','CITY LOOP',0,-.014,2.09,.085,(.6,.6,.58),OSW,.0005); g.box('trim',-.11,-.03,1.25,.11,-.015,1.62,(.5,.5,.48)); g.objects('busstop')
    g=G(); [g.cbox('metal',x,0,-.3,.08,.08,2.75,(.10,.11,.12)) for x in(-1.0,1.0)]; g.box('trim',-1.25,-.03,1.85,1.25,.03,2.35,(.06,.09,.14)); g.text('trim','YPSILANTI',0,-.034,2.10,.30,(.60,.60,.57),OSW,.001); g.push(0,0,0,math.pi); g.text('trim','YPSILANTI',0,-.034,2.10,.30,(.60,.60,.57),OSW,.001); g.pop(); g.objects('stationsign')
    # yellow step the conductor puts down beside the coach door
    g=G(); g.box('trim',-.25,-.18,0,.25,.18,.24,(.50,.38,.04)); g.box('black',-.23,-.16,.24,.23,.16,.246,(.05,.05,.05)); g.objects('stepbox')
if want('ride'):
    def spoked(name,r,w,ns,rim):
        g=G(); M=np.array([[0,0,1,0],[1,0,0,0],[0,1,0,0],[0,0,0,1.]]); g.pushm(M); t=[(r-w*.5+w*.5*math.cos(a),w*.5*math.sin(a)) for a in LS(0,2*math.pi,8)]; g.lathe('tire',t[::-1],36,(.045,.045,.045)); q=r-w; g.lathe('metal',[(q+.004,-w*.42),(q-.012,-w*.42),(q-.020,0),(q-.012,w*.42),(q+.004,w*.42)][::-1],36,rim); g.lathe('metal',[(.018,-.045),(.024,-.03),(.013,-.015),(.013,.015),(.024,.03),(.018,.045),(0,.045)],8,(.35,.35,.35))
        for i in range(ns): a=2*math.pi*i/ns; s=1 if i%2 else -1; b=a+(.9 if i%4<2 else -.9)*.35; g.tube('metal',[(.022*math.cos(b),.022*math.sin(b),s*.028),((q-.015)*math.cos(a),(q-.015)*math.sin(a),0)],.0014,3,(.45,.45,.45))
        g.pop(); g.objects(name)
    spoked('bikewheel',.343,.038,28,(.38,.38,.385))
    P=(1,1,1); g=G(); BB=(0,-.10,.29); ST=(0,-.245,.80); HT=(0,.365,.845); HB=(0,.415,.665); RA=(0,-.53,.343)
    T=lambda a,b,r,c=P,m='paint',n=8:g.tube(m,[a,b],r,n,c)
    T(BB,ST,.0165); T((0,-.235,.765),(0,.370,.825),.0165); T(BB,HB,.020); g.tube('paint',[(0,.355,.88),(0,.425,.635)],.021,8,P)
    for s in(1,-1): g.tube('paint',[(s*.025,-.13,.29),(s*.055,-.24,.30),(s*.062,-.53,.343)],.010,6,P); g.tube('paint',[(s*.014,-.24,.785),(s*.045,-.32,.68),(s*.062,-.53,.343)],.008,6,P); g.tube('black',[(s*.055,-.50,.70),(s*.055,-.80,.70),(s*.055,-.50,.70)],.006,5,BLK); g.tube('black',[(s*.055,-.75,.70),(s*.065,-.54,.36)],.005,5,BLK)
    [g.box('black',-.055,y-.006,.695,.055,y+.006,.705,BLK) for y in(-.79,-.68,-.57,-.50)]; g.box('taillight',-.025,-.815,.66,.025,-.80,.71)
    T((0,-.245,.80),(0,-.278,.945),.0135,ALU,'metal'); g.tube('black',[(0,-.235,.785),(0,-.243,.81)],.021,8,BLK)
    # saddle
    sd=[]
    for y,w,z in((-.42,.075,.985),(-.38,.082,.99),(-.30,.066,.982),(-.22,.032,.978),(-.15,.018,.975),(-.135,.008,.965)): sd.append([(w*math.cos(a),y,z+.022*math.sin(a)-(.018 if math.sin(a)<0 else 0)) for a in LS(0,2*math.pi,11)[:-1]])
    g.grid('black',sd,(.035,.035,.036),cv=True); g.poly('black',sd[0],(.035,.035,.036)); g.grid('metal',[[(-.012,-.13,.33),(-.012,-.52,.372)],[(-.0125,-.13,.322),(-.0125,-.52,.365)]],(.12,.11,.10),smooth=False); g.tube('metal',[(.030,-.10,.245),(.030,-.52,.305)],.004,4,(.13,.12,.11)); g.tube('metal',[(.030,-.10,.335),(.030,-.52,.385)],.004,4,(.13,.12,.11)); g.tube('metal',[(-.03,-.42,.30),(-.14,-.40,.03)],.007,5,(.2,.2,.2))
    for ang in LS(2.2,.35,9)[:0]: pass
    def fender(cy,cz,r,a0,a1): g.grid('black',[[(x,cy+(r-(abs(x)/.028)**2*.012)*math.cos(a),cz+(r-(abs(x)/.028)**2*.012)*math.sin(a)) for x in LS(-.028,.028,5)] for a in LS(a0,a1,14)],(.03,.03,.031),flip=True); g.grid('black',[[(x,cy+(r-.003-(abs(x)/.028)**2*.012)*math.cos(a),cz+(r-.003-(abs(x)/.028)**2*.012)*math.sin(a)) for x in LS(-.028,.028,5)] for a in LS(a0,a1,14)],(.03,.03,.031))
    fender(-.53,.343,.372,.5,3.3); g.tube('metal',[(-.05,.10,.44),(-.05,.10,.60)],.001,3,ALU) ; g.objects('bike')
    # front end, origin on the steering axis at y=.41
    g=G(); g.push(0,-.41,0); 
    for s in(1,-1): g.tube('paint',[(s*.045,.438,.655),(s*.050,.47,.55),(s*.052,.553,.343)],[.0125,.012,.008],7,P)
    g.box('paint',-.05,.415,.64,.05,.455,.665,P); T((0,.352,.88),(0,.345,.955),.014,ALU,'metal'); g.tube('metal',[(0,.345,.95),(0,.42,.975)],.014,7,ALU); g.tube('metal',[(-.31,.36,1.03),(-.20,.375,1.03),(-.07,.42,.98),(.07,.42,.98),(.20,.375,1.03),(.31,.36,1.03)],.011,7,ALU); [g.tube('black',[(s*.20,.375,1.03),(s*.32,.358,1.03)],.0165,8,(.035,.035,.035)) for s in(1,-1)]; [g.tube('metal',[(s*.19,.40,1.02),(s*.29,.415,1.0)],.005,5,ALU) for s in(1,-1)]; [g.tube('black',[(s*.17,.40,1.03),(s*.08,.50,1.02),(0,.47,.86),(s*.02,.44,.70)],.0035,4,BLK) for s in(1,-1)]; g.cyl('headlight',0,.475,.86,.028,.03,10,(1,1,1)); g.box('metal',-.022,.40,.86,.022,.47,.885,(.2,.2,.2)); fender(.553,.343,.372,.35,2.55); g.pop(); g.objects('bikefork')
    g=G(); g.pushm(np.array([[0,0,1,0],[1,0,0,0],[0,1,0,0],[0,0,0,1.]])); g.lathe('metal',[(.088,.026),(.092,.030),(.088,.034),(.070,.032),(.070,.028),(.088,.026)],26,(.16,.16,.16)); [g.tube('metal',[(0,0,.032),(.075*math.cos(a),.075*math.sin(a),.030)],.006,4,(.2,.2,.2)) for a in np.arange(5)*1.2566]; g.cyl('metal',0,0,-.06,.017,.12,8,(.2,.2,.2)); g.pop()
    for s,z in((1,-1),(-1,1)): g.tube('metal',[(s*.062,0,0),(s*.072,0,z*.17)],.010,6,ALU); g.objects
    g.objects('bikecrank'); g=G(); g.box('black',-.045,-.045,-.010,.045,.045,.010,(.035,.035,.035)); g.objects('bikepedal')
    # kick scooter
    g=G(); g.grid('trim',[[(x*(1-.35*max(0,(abs(y)-.24)/.12)**2),y,.098) for x in LS(-.062,.062,3)] for y in LS(-.36,.34,9)],(.045,.045,.047),flip=True); g.box('metal',-.05,-.36,.066,.05,.32,.094,(.32,.33,.335)); g.tube('metal',[(0,.30,.085),(0,.38,.17),(0,.43,.27)],.022,8,P); [g.box('metal',s*.034-.005,-.46,.075,s*.034+.005,-.33,.10,(.3,.3,.3)) for s in(1,-1)]; g.grid('metal',[[(x,-.42+.118*math.cos(a),.10+.118*math.sin(a)) for x in(-.028,.028)] for a in LS(1.0,2.9,8)],(.25,.25,.25),flip=True); g.objects('scooter')
    g=G(); g.push(0,-.43,0); g.tube('metal',[(0,.445,.20),(0,.415,.40),(0,.355,.93)],.0185,8,P); g.tube('metal',[(0,.40,.50),(0,.38,.66)],.023,8,(.10,.10,.10)); g.tube('metal',[(-.22,.35,.945),(.22,.35,.945)],.011,7,ALU); [g.tube('black',[(s*.12,.35,.945),(s*.235,.35,.945)],.0165,8,(.035,.035,.035)) for s in(1,-1)]; [g.tube('metal',[(s*.032,.45,.21),(s*.032,.475,.10)],.010,5,(.3,.3,.3)) for s in(1,-1)]; g.box('metal',-.042,.43,.19,.042,.47,.22,(.3,.3,.3)); g.pop(); g.objects('scooterfork')
    g=G(); g.pushm(np.array([[0,0,1,0],[1,0,0,0],[0,1,0,0],[0,0,0,1.]])); g.lathe('tire',[(.075,-.014),(.095,-.013),(.10,0),(.095,.013),(.075,.014)][::-1],20,(.05,.05,.05)); g.lathe('metal',[(.076,-.011),(.02,-.014)],14,(.3,.3,.3)); g.lathe('metal',[(.02,.014),(.076,.011)],14,(.3,.3,.3)); g.pop(); g.objects('scooterwheel')
    # kayak, origin at the waterline
    g=G(); L=3.25; ys=LS(-L/2,L/2,41); f=lambda y:max(.012,(1-abs(2*y/L)**2.4)**.75); hull=[]; dk=[]
    for y in ys:
        w=.375*f(y); r=.10*abs(2*y/L)**3; hull.append([(w*math.cos(a),y,.13+r*1.1+(.23+r*.7)*math.sin(a)*(abs(math.sin(a))**-.35 if abs(math.sin(a))>.01 else 1)*(.35+.65*f(y))) for a in LS(-math.pi,0,13)]); dk.append([(w*q,y,.13+r*1.1+(.10+.045*(y>0))*(1-q*q)*f(y)) for q in LS(-1,1,15)])
    g.grid('trim',hull,P); D_=np.array(dk); inC=lambda y,x:(x/.235)**2+((y+.12)/.46)**2<1
    for i in range(40):
        for j in range(14):
            q=[D_[i][j],D_[i][j+1],D_[i+1][j+1],D_[i+1][j]]; c_=np.mean(q,0)
            if not inC(c_[1],c_[0]): g.poly('trim',q,(.97,.97,.97))
    top_=lambda x,y:.13+.11*abs(2*y/L)**3+(.10+.045*(y>0))*(1-(x/(.375*f(y)))**2)*f(y); rim=[(.255*math.cos(a),-.12+.485*math.sin(a)) for a in LS(0,2*math.pi,29)]; g.tube('black',[(x,y,top_(x,y)+.022) for x,y in rim],.016,6,(.03,.03,.03)); g.grid('black',[[(x*1.05,-.12+(y+.12)*1.05,top_(x,y)+.004),(x,y,top_(x,y)+.03),(x*.95,-.12+(y+.12)*.95,-.02)] for x,y in rim],(.04,.04,.04)); g.grid('black',[[(x*1.05,-.12+(y+.12)*1.05,top_(x,y)+.004),(x,y,top_(x,y)+.03),(x*.95,-.12+(y+.12)*.95,-.02)] for x,y in rim],(.04,.04,.04),flip=True)
    g.poly('black',[(x*.95,y,-.03) for x,y in rim[:-1]],(.03,.03,.03)); g.box('black',-.19,-.42,-.02,.19,-.05,.06,(.05,.05,.052)); g.box('black',-.17,-.47,.02,.17,-.41,.36,(.05,.05,.052)); [g.tube('black',[(s*.03,y,.30 if y>0 else .25),(s*.03,y+.10,.29 if y>0 else .24)],.010,5,BLK) for s in(1,-1) for y in(1.18,-1.32)]; g.tube('black',[(-.22,.55,.275),(.0,.85,.292),(.22,.55,.275)],.004,4,(.05,.05,.05)); g.tube('black',[(-.18,.88,.25),(.0,.60,.31),(.18,.88,.25)],.004,4,(.05,.05,.05)); g.objects('kayak')
    g=G(); g.tube('metal',[(-1.08,0,0),(1.08,0,0)],.0145,8,(.05,.05,.05))
    for s in(1,-1):
        o=[(s*1.0,.0),(s*1.02,.05),(s*1.12,.085),(s*1.32,.09),(s*1.44,.06),(s*1.47,0),(s*1.44,-.055),(s*1.32,-.08),(s*1.12,-.07),(s*1.02,-.035)]; [g.poly('trim',[(x,q,z) for x,z in o][::k],(.50,.38,.06)) for q,k in((.006,s),(-.006,-s))]
    g.objects('paddle')
    # somebody at the wheel, seen through glass: hips at the origin
    g=G(); el=lambda cx,cy,rx,ry,z:[(cx+rx*math.cos(a),cy+ry*math.sin(a),z) for a in LS(0,2*math.pi,11)[:-1]]
    g.grid('cloth',[el(0,.0,.16,.12,0),el(0,-.02,.17,.12,.12),el(0,-.05,.18,.12,.30),el(0,-.07,.20,.11,.42),el(0,-.07,.15,.09,.49),el(0,-.06,.07,.07,.54)],P,cv=True); g.grid('skin',[el(0,-.05,.05,.055,.52),el(0,-.04,.055,.065,.60),el(0,-.025,.072,.09,.66),el(0,-.03,.078,.10,.74),el(0,-.035,.06,.075,.81),el(0,-.035,.01,.01,.84)],(.36,.22,.15),cv=True); g.grid('skin',[el(0,-.045,.075,.085,.67),el(0,-.042,.085,.105,.75),el(0,-.045,.068,.085,.83),el(0,-.045,.01,.01,.86)],(.03,.022,.018),cv=True)
    for s in(1,-1): g.tube('cloth',[(s*.19,-.06,.42),(s*.24,.10,.22),(s*.16,.36,.30)],[.055,.048,.036],7,P); g.tube('skin',[(s*.16,.36,.30),(s*.15,.43,.33)],[.034,.03],6,(.36,.22,.15)); g.tube('cloth',[(s*.09,.0,.04),(s*.12,.40,.10),(s*.12,.62,-.15)],[.085,.07,.055],7,(.25,.27,.32))
    g.objects('driver')
if want('wheel'): wheel('wheelA','A'); wheel('wheelB','B'); wheel('wheelT','T',.45,.28,24)
if __name__=='__main__':
    export(OUT if not ONLY else '/tmp/vehicles_part.glb'); cnt={}
    for ob in bpy.data.objects:
        if ob.type=='MESH': k,m_=ob.name.split('|'); cnt.setdefault(k,{}); m_=m_.split('.')[0]; cnt[k][m_]=cnt[k].get(m_,0)+sum(len(p.vertices)-2 for p in ob.data.polygons)
    for k,v in cnt.items(): print(k,sum(v.values()),v)
