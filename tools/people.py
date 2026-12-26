# Builds the people: morphs the CC0 MakeHuman base mesh into varied adults, dresses them (cloth simulation), paints and bakes
# one 1024 texture set each, reduces them, binds them to a 28 bone skeleton and writes assets/people.glb.
# Usage: MH=/path/to/mpfb2 python3 tools/people.py build name[,name]   one or more characters into $WORK
#        python3 tools/people.py pack                                 all finished characters into assets/people.glb + assets/people/
# Coordinates in here are Blender's: x = the person's right, y = forward, z = up, metres. Three.js gets (x, z, -y).
import os,sys,json,gzip,math,functools
import numpy as np
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); WORK=os.environ.get('WORK','/tmp/people/work'); MH=os.environ.get('MH','/tmp/people/src/mpfb2')+'/src/mpfb/data/'
os.makedirs(WORK,exist_ok=True)
BONES=['hips','spine','chest','upper','neck','head']+[b+s for s in 'LR' for b in ['clav','arm','fore','hand','fing','tip','thumb','thigh','shin','foot','toe']]
BONES+=['lid','eyeL','eyeR']
BI={b:i for i,b in enumerate(BONES)}
PARENT={'hips':None,'spine':'hips','chest':'spine','upper':'chest','neck':'upper','head':'neck','lid':'head','eyeL':'head','eyeR':'head'}
for s in 'LR': PARENT.update({'clav'+s:'upper','arm'+s:'clav'+s,'fore'+s:'arm'+s,'hand'+s:'fore'+s,'fing'+s:'hand'+s,'tip'+s:'fing'+s,'thumb'+s:'hand'+s,'thigh'+s:'hips','shin'+s:'thigh'+s,'foot'+s:'shin'+s,'toe'+s:'foot'+s})

# ---------- base mesh ----------
@functools.lru_cache(None)
def base():
    v=[];vt=[];faces={};g=None
    for l in open(MH+'3dobjs/base.obj'):
        if l.startswith('v '): v.append([float(a) for a in l.split()[1:4]])
        elif l.startswith('vt '): vt.append([float(a) for a in l.split()[1:3]])
        elif l.startswith('g '): g=l.split()[1]
        elif l.startswith('f '): faces.setdefault(g,[]).append([tuple(int(a)-1 for a in q.split('/')[:2]) for q in l.split()[1:]])
    return np.array(v),np.array(vt),faces
@functools.lru_cache(None)
def target(path):
    f=MH+'targets/'+path+'.target.gz'; idx=[];d=[]
    with gzip.open(f,'rt') as h:
        for l in h:
            if l[0]=='#' or not l.strip(): continue
            a=l.split(); idx.append(int(a[0])); d.append([float(x) for x in a[1:4]])
    return np.array(idx,int),np.array(d).reshape(-1,3)
def morph(c):
    v=base()[0].copy()
    def add(p,w):
        if abs(w)<1e-3: return
        i,d=target(p); v[i]+=d*w
    G={'male':c['gender'],'female':1-c['gender']}; a=c['age']; o=min(1,max(0,(a-25)/65)); A={'young':1-o,'old':o}
    def tri(x,n): return {'min'+n:max(0,1-2*x),'average'+n:1-abs(2*x-1),'max'+n:max(0,2*x-1)}
    Mu=tri(c['muscle'],'muscle'); We=tri(c['weight'],'weight'); tot=sum(c['race'].values())
    for g,wg in G.items():
        for ag,wa in A.items():
            for r,wr in c['race'].items(): add(f'macrodetails/{r}-{g}-{ag}',wg*wa*wr/tot)
            for m,wm in Mu.items():
                for w,ww in We.items(): add(f'macrodetails/universal-{g}-{ag}-{m}-{w}',wg*wa*wm*ww)
    for t,w in c.get('targets',{}).items():
        for q in ([t.replace('*','l-',1),t.replace('*','r-',1)] if '*' in t else [t]): add(q,w)
    v=np.stack([-v[:,0],v[:,2],v[:,1]],1)*.1
    body=v[:13380]; k=c['height']/(body[:,2].max()-body[:,2].min()); v*=k; v[:,2]-=v[:13380,2].min(); return v
@functools.lru_cache(None)
def groups(): return {k:np.concatenate([np.arange(a,b+1) for a,b in r]) for k,r in json.load(open(MH+'mesh_metadata/basemesh_vertex_groups.json')).items()}
def joints(v):
    j=lambda n:v[groups()['joint-'+n]].mean(0); J={'hips':j('pelvis'),'spine':j('spine-4')*.5+j('spine-3')*.5,'chest':j('spine-2'),'upper':j('spine-1'),'neck':j('neck'),'head':j('head')}
    for s,l in (('L','l'),('R','r')):
        J.update({'clav'+s:j(l+'-clavicle'),'arm'+s:j(l+'-shoulder'),'fore'+s:j(l+'-elbow'),'hand'+s:j(l+'-hand'),'fing'+s:(j(l+'-finger-2-1')+j(l+'-finger-3-1')+j(l+'-finger-4-1'))/3,'tip'+s:(j(l+'-finger-2-2')+j(l+'-finger-3-2')+j(l+'-finger-4-2'))/3,'thumb'+s:j(l+'-finger-1-2'),'thigh'+s:j(l+'-upper-leg'),'shin'+s:j(l+'-knee'),'foot'+s:j(l+'-ankle'),'toe'+s:j(l+'-foot-1')})
        J['_end'+s]=j(l+'-finger-3-4'); J['_th'+s]=j(l+'-finger-1-4')
    J['eyeL']=j('l-eye');J['eyeR']=j('r-eye');J['lid']=(J['eyeL']+J['eyeR'])/2; return J
@functools.lru_cache(None)
def weights():
    W=np.zeros((19158,len(BONES)),np.float32); src=json.load(open(MH+'rigs/standard/weights.game_engine.json'))['weights']
    mp={'pelvis':'hips','spine_01':'spine','spine_02':'chest','spine_03':'upper','neck_01':'neck','head':'head','Root':'hips'}
    for l,s in (('l','L'),('r','R')):
        mp.update({'clavicle_'+l:'clav'+s,'upperarm_'+l:'arm'+s,'lowerarm_'+l:'fore'+s,'hand_'+l:'hand'+s,'thumb_01_'+l:'hand'+s,'thumb_02_'+l:'thumb'+s,'thumb_03_'+l:'thumb'+s,'thigh_'+l:'thigh'+s,'calf_'+l:'shin'+s,'foot_'+l:'foot'+s,'ball_'+l:'toe'+s})
        for f in ('index','middle','ring','pinky'): mp.update({f'{f}_01_{l}':'fing'+s,f'{f}_02_{l}':'tip'+s,f'{f}_03_{l}':'tip'+s})
    for b,L in src.items():
        for i,w in L: W[int(i),BI[mp[b]]]+=w
    for g,b in (('helper-l-eye','eyeL'),('helper-r-eye','eyeR')): W[groups()[g]]=0; W[groups()[g],BI[b]]=1
    full=json.load(open(MH+'rigs/standard/weights.default.json'))['weights']
    for k in ('orbicularis03.L','orbicularis03.R'):
        for i,w in full[k]: w=min(1,w*1.15); W[int(i)]*=1-w; W[int(i),BI['lid']]+=w
    s=W.sum(1,keepdims=True); W=np.where(s>0,W/np.maximum(s,1e-9),0); return W
# ---------- posing (used once, to move the arms from the A pose to a relaxed stance) ----------
def rot(axis,a):
    x,y,z=np.array(axis,float)/np.linalg.norm(axis); c,s=math.cos(a),math.sin(a); C=1-c
    return np.array([[x*x*C+c,x*y*C-z*s,x*z*C+y*s],[y*x*C+z*s,y*y*C+c,y*z*C-x*s],[z*x*C-y*s,z*y*C+x*s,z*z*C+c]])
def between(a,b):
    a=a/np.linalg.norm(a);b=b/np.linalg.norm(b);c=np.cross(a,b);n=np.linalg.norm(c); return np.eye(3) if n<1e-6 else rot(c,math.atan2(n,a@b))
def repose(v,J,W,R):   # R: world space rotation given to each bone (about its own joint), inherited by children
    M={}; P={}
    for b in BONES:
        p=PARENT[b]; Rp=M[p] if p else np.eye(3); P[b]=(P[p]+Rp@(J[b]-J[p])) if p else J[b]; M[b]=R.get(b,np.eye(3))@Rp
    o=np.zeros_like(v)
    for b,i in BI.items(): w=W[:,i:i+1]; o+=w*((v-J[b])@M[b].T+P[b])
    un=W.sum(1)==0; o[un]=v[un]; N=dict(J); N.update(P)
    for s in 'LR': N['_end'+s]=P['tip'+s]+M['tip'+s]@(J['_end'+s]-J['tip'+s]); N['_th'+s]=P['thumb'+s]+M['thumb'+s]@(J['_th'+s]-J['thumb'+s])
    return o,N
def relaxed(v,J,abd=13,flex=16):
    W=weights(); R={}
    for s,k in (('L',-1),('R',1)):
        u=J['fore'+s]-J['arm'+s]; a=math.radians(abd); R['arm'+s]=between(u,np.array([k*math.sin(a),-.03,-math.cos(a)]))
        R['clav'+s]=rot([0,1,0],k*math.radians(3)); base_=R['arm'+s]@R['clav'+s]; f=base_@(J['hand'+s]-J['fore'+s]); e=math.radians(flex); R['fore'+s]=between(f,np.array([k*.10,math.sin(e),-math.cos(e)]))
        h=R['fore'+s]@base_@(J['tip'+s]-J['hand'+s]); R['hand'+s]=between(h,np.array([k*.02,math.sin(e)*.75,-1]))
    v2,J2=repose(v,J,W,R)
    for s,k in (('L',-1),('R',1)): # curl the fingers: turn about the knuckle line
        kn=J2['tip'+s]-J2['fing'+s]; palm=np.array([-k,0,0.]); ax=np.cross(kn,palm); ax/=np.linalg.norm(ax); J2['_ax'+s]=ax
    v3,J3=repose(v2,J2,W,{**{'fing'+s:rot(J2['_ax'+s],.20) for s in 'LR'},**{'tip'+s:rot(J2['_ax'+s],.36) for s in 'LR'},**{'thumb'+s:between(J2['_th'+s]-J2['thumb'+s],.52*(J2['_th'+s]-J2['thumb'+s])/np.linalg.norm(J2['_th'+s]-J2['thumb'+s])+.48*(J2['tip'+s]-J2['fing'+s])/np.linalg.norm(J2['tip'+s]-J2['fing'+s])) for s in 'LR'}})
    return v3,J3
def stance(v,J,gap=.105): # bring the feet under the hips
    W=weights(); R={}
    for s,k in (('L',-1),('R',1)):
        L=np.linalg.norm(J['foot'+s]-J['thigh'+s]); dx=k*gap*1.0-J['thigh'+s][0]; cur=J['foot'+s]-J['thigh'+s]; want=np.array([dx,cur[1],-math.sqrt(max(.1,L*L-dx*dx-cur[1]**2))]); q=between(cur,want); R['thigh'+s]=q; R['foot'+s]=q.T@rot([0,0,1],k*math.radians(3))
    v,J=repose(v,J,W,R); dz=v[:13380][W[:13380,[BI['footL'],BI['footR'],BI['toeL'],BI['toeR']]].sum(1)>.5][:,2].min(); v[:,2]-=dz; return v,{k:q-[0,0,dz] for k,q in J.items()}
# ---------- Blender helpers ----------
def bl():
    import bpy; return bpy
def reset(): bl().ops.wm.read_factory_settings(use_empty=True)
def obj(name,v,f,W=None,smooth=True,attrs=None):
    bpy=bl(); m=bpy.data.meshes.new(name); m.from_pydata(np.asarray(v).tolist(),[],[list(map(int,q)) for q in f]); m.update(); o=bpy.data.objects.new(name,m); bpy.context.scene.collection.objects.link(o)
    if W is not None:
        for i in range(W.shape[1]):
            a=m.attributes.new('w%d'%i,'FLOAT','POINT'); a.data.foreach_set('value',W[:,i].astype(np.float32))
    for k,x in (attrs or {}).items(): a=m.attributes.new(k,'FLOAT','POINT'); a.data.foreach_set('value',np.asarray(x,np.float32))
    if smooth: m.shade_smooth()
    return o
def arr(o):
    m=o.data; v=np.empty(len(m.vertices)*3,np.float32); m.vertices.foreach_get('co',v); return v.reshape(-1,3).astype(float),[tuple(p.vertices) for p in m.polygons]
def attr(o,k):
    a=o.data.attributes[k]; x=np.empty(len(a.data),np.float32); a.data.foreach_get('value',x); return x
def getW(o): return np.stack([attr(o,'w%d'%i) for i in range(len(BONES))],1)
def normals(v,f):
    n=np.zeros_like(v); T=np.array([(q[0],q[i],q[i+1]) for q in f for i in range(1,len(q)-1)]); c=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]])
    for i in range(3): np.add.at(n,T[:,i],c)
    return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12)
def modify(o,kind,**k):
    bpy=bl(); m=o.modifiers.new('m',kind)
    for a,b in k.items(): setattr(m,a,b)
    dg=bpy.context.evaluated_depsgraph_get(); me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); old=o.data; o.data=me; bpy.data.meshes.remove(old); return o
def cut(o,co,no,mask=None,keep_neg=True):  # slice a mesh by a plane; mask(verts)->bool limits it to part of the mesh
    import bmesh; bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); V=np.array([v.co[:] for v in bm.verts]); M=mask(V,o) if mask else np.ones(len(V),bool)
    gf=[f for f in bm.faces if all(M[v.index] for v in f.verts)]; gv={v for f in gf for v in f.verts}; ge={e for f in gf for e in f.edges}
    bmesh.ops.bisect_plane(bm,geom=list(gv)+list(ge)+gf,plane_co=co,plane_no=no,clear_outer=keep_neg,clear_inner=not keep_neg)
    loose=[v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm,geom=loose,context='VERTS'); bm.to_mesh(o.data); bm.free(); o.data.update(); return o
def sub(g): # a piece of the base mesh by group names -> (indices, faces)
    F=[[a for a,b in f] for n in g for f in base()[2][n]]; ids=np.unique([a for f in F for a in f]); mp={a:i for i,a in enumerate(ids)}; return ids,[[mp[a] for a in f] for f in F]
ARM=[BI[b+s] for b in ('arm','fore','hand','fing','tip','thumb') for s in 'LR']; LEG=[BI[b+s] for b in ('thigh','shin','foot','toe') for s in 'LR']
def sleeve_mask(o): return getW(o)[:,ARM].sum(1)>.5
def cloth(o,colliders,pin,frames=45,expand=.06,mass=.35,stiff=12,bend=.6,air=1.5,quality=6,dist=.004,selfc=False):
    bpy=bl(); g=o.vertex_groups.new(name='pin')
    for i,w in enumerate(pin):
        if w>.01: g.add([i],float(w),'REPLACE')
    for c in colliders:
        c.modifiers.new('col','COLLISION'); c.collision.thickness_outer=dist; c.collision.cloth_friction=8
    m=o.modifiers.new('cloth','CLOTH'); s=m.settings; s.quality=quality; s.mass=mass; s.tension_stiffness=s.compression_stiffness=stiff; s.shear_stiffness=stiff*.4; s.bending_stiffness=bend; s.tension_damping=s.compression_damping=6; s.air_damping=air; s.shrink_min=s.shrink_max=-expand; s.vertex_group_mass='pin'; s.pin_stiffness=1
    m.collision_settings.use_collision=True; m.collision_settings.collision_quality=2; m.collision_settings.distance_min=dist; m.collision_settings.use_self_collision=selfc; m.collision_settings.self_distance_min=.004; m.point_cache.frame_start=1; m.point_cache.frame_end=frames+1
    S=bpy.context.scene
    for f in range(1,frames+1): S.frame_set(f)
    dg=bpy.context.evaluated_depsgraph_get(); v=np.array([p.co[:] for p in o.evaluated_get(dg).data.vertices]); o.modifiers.clear(); o.vertex_groups.clear(); o.data.vertices.foreach_set('co',v.astype(np.float32).ravel()); o.data.update()
    for c in colliders: c.modifiers.clear()
    S.frame_set(1); return o

# ---------- noise ----------
def _h(i,j,k):
    n=(i*374761393+j*668265263+k*2147483647%1000003*69069)&0x7fffffff; n=((n^(n>>13))*1274126177)&0x7fffffff; return ((n^(n>>16))&0xffff)/65535.
def vnoise(p):
    i=np.floor(p).astype(np.int64); f=p-i; f=f*f*(3-2*f); r=0
    for a in (0,1):
        for b in (0,1):
            for c in (0,1): r=r+_h(i[:,0]+a,i[:,1]+b,i[:,2]+c)*np.abs(1-a-f[:,0])*np.abs(1-b-f[:,1])*np.abs(1-c-f[:,2])
    return r
def fbm(p,fr,o=4,seed=0):
    r=0;a=.5;t=0
    for k in range(o): r=r+a*vnoise(p*fr+seed*17.3+k*5.1); t+=a; a*=.5; fr*=2.03
    return r/t   # 0..1, mean .5
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def lerp(a,b,t): return a+(b-a)*t
def line(d,w): return 1-ss(w*.5,w,np.abs(d))   # soft line where distance d is near 0

# ---------- garments ----------
class Part:   # hi mesh plus everything the painter needs. r = rest position before the drape
    def __init__(s,name,v,f,W,region,paint,tris,r=None,charts=None,dens=1,double=False,keepuv=None,lod=.17,extra=None): s.__dict__.update(name=name,v=np.asarray(v,float),f=[tuple(map(int,q)) for q in f],W=np.asarray(W,np.float32),region=region,paint=paint,tris=tris,r=np.asarray(v if r is None else r,float).copy(),charts=charts,dens=dens,keepuv=keepuv,lod=lod,extra=extra or {})
def bvh(v,f):
    from mathutils.bvhtree import BVHTree
    return BVHTree.FromPolygons([tuple(p) for p in v],[tuple(q) for q in f])
def grid(P,close_u=True): # P[u][v] points -> verts, faces
    P=np.asarray(P); U,V=P.shape[:2]; F=[]
    for i in range(U if close_u else U-1):
        for j in range(V-1): a=i*V+j; b=((i+1)%U)*V+j; F.append((a,b,b+1,a+1))
    return P.reshape(-1,3),F
def nearW(p,src_v,src_W):
    from scipy.spatial import cKDTree
    d,i=cKDTree(src_v).query(p,k=4); w=1/(d+1e-4); w/=w.sum(1,keepdims=True); return (src_W[i]*w[...,None]).sum(1)
def convexify(v,mask,z1,amount=.85,cy=0): # bridge the hollows of the body, as cloth does
    from scipy.spatial import ConvexHull
    o=v.copy(); idx=np.where(mask&(v[:,2]<z1))[0]
    for i in idx:
        pass
    zs=np.unique(np.round(v[idx,2]/.012).astype(int))
    for k in zs:
        sel=idx[np.abs(v[idx,2]-k*.012)<=.0061]; near_=idx[np.abs(v[idx,2]-k*.012)<.02]
        if len(near_)<8: continue
        q=v[near_][:,:2]; H=ConvexHull(q); e=H.equations; c=np.array([0,q[:,1].mean()])
        for i in sel:
            d=v[i,:2]-c; r=np.linalg.norm(d)+1e-9; d/=r; den=e[:,:2]@d; t=-(e[:,:2]@c+e[:,2]); R=np.min(np.where(den>1e-6,t/np.where(den>1e-6,den,1),9)); a=amount*float(ss(z1,z1-.07,v[i,2])); o[i,:2]=c+d*(r+a*max(0,R-r))
    return o
def smooth_part(o,mask,n=6):
    import bmesh; bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    for _ in range(n): bmesh.ops.smooth_vert(bm,verts=[v for v in bm.verts if mask[v.index] and not v.is_boundary],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=False)
    bm.to_mesh(o.data); bm.free(); o.data.update()
def drop(o,fn):
    import bmesh; V,_=arr(o); w=getW(o); m=fn(V,w); bm=bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm,geom=[x for x in bm.verts if m[x.index]],context='VERTS'); bm.to_mesh(o.data); bm.free(); o.data.update()
def arm_t(p,J,s): # 0 shoulder .. 1 elbow .. 2 wrist
    a,b,c=J['arm'+s],J['fore'+s],J['hand'+s]; t1=((p-a)@(b-a))/((b-a)@(b-a)); t2=((p-b)@(c-b))/((c-b)@(c-b)); return np.where(t2>0,1+t2,np.minimum(t1,1))
def pants(c,B,J,v,W):
    k=c['pants']; i,f=sub(['helper-tights']); T=v[i]; n=normals(T,f); wt=W[i]; ease={'slim':.004,'regular':.011,'loose':.018}[k['fit']]; low=k.get('flare',.006)
    kz=J['shinL'][2]; T2=T+n*(ease+low*ss(kz+.1,kz-.25,T[:,2]))[:,None]; o=obj('pants',T2,f,wt); waist=J['hips'][2]+.075; hem=k.get('hem',.035)
    drop(o,lambda V,w:w[:,ARM].sum(1)>.5); cut(o,(0,0,waist),(0,0,1)); cut(o,(0,0,.135),(0,0,-1)); tube_down(o,.135,hem,J,*{'slim':(.050,.074),'regular':(.060,.088),'loose':(.068,.096)}[k['fit']]); modify(o,'SUBSURF',levels=1,render_levels=1)
    V,_=arr(o); v2=convexify(V,V[:,2]>J['hips'][2]-.02,waist+1,.6); o.data.vertices.foreach_set('co',v2.astype(np.float32).ravel()); V=v2
    if k.get('fine'): modify(o,'SUBSURF',levels=1,render_levels=1); V,_=arr(o)
    r=V.copy(); pin=np.maximum(np.clip((V[:,2]-(waist-.05))/.03,0,1),np.clip((hem+.035-V[:,2])/.02,0,1)); cloth(o,B,pin,frames=k.get('frames',38),expand=k.get('slack',.07),mass=.45 if k['kind']=='denim' else .3,bend=k.get('bend',.8)); V,F=arr(o)
    ch=leg_chart(r,J); return Part('pants',V,F,getW(o),2,PAINT[k['kind']],2300,r=r,charts=ch,extra=dict(k=k,waist=waist)),o
def tube_down(o,z0,hem,J,rx,ry,n=5):
    import bmesh; bm=bmesh.new(); bm.from_mesh(o.data)
    for sg in (-1,1):
        E=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z-z0)<.002 and v.co.x*sg>0 for v in e.verts)]; V={v for e in E for v in e.verts}; c=sum((v.co for v in V),__import__('mathutils').Vector())/len(V); R=sum((v.co-c).length for v in V)/len(V)
        
        for i in range(n):
            q=bmesh.ops.extrude_edge_only(bm,edges=E)['geom']; E=[e for e in q if isinstance(e,bmesh.types.BMEdge)]; t=(i+1)/n
            for v in {v for e in E for v in e.verts}: v.co.z=z0+(hem-z0)*t
    for v in bm.verts:
        if v.co.z<.36:
            sg=1 if v.co.x>0 else -1; s_='R' if sg>0 else 'L'; F=J['foot'+s_]; K=J['shin'+s_]; u=min(1,max(0,(v.co.z-F[2])/(K[2]-F[2]))); ax=F[:2]*(1-u)+K[:2]*u; c=(ax[0]+sg*.002,ax[1]-.004*(1-u*2.5)); a=math.atan2((v.co.y-c[1])/ry,(v.co.x-c[0])/rx); t=float(ss(.36,.12,v.co.z)); v.co.x+=(c[0]+math.cos(a)*rx-v.co.x)*t; v.co.y+=(c[1]+math.sin(a)*ry-v.co.y)*t
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free(); o.data.update()
def leg_axis(z,J,s): # centre of the leg at height z
    a,b,c=J['thigh'+s],J['shin'+s],J['foot'+s]; t=np.clip((a[2]-z)/(a[2]-b[2]),0,1); u=np.clip((b[2]-z)/(b[2]-c[2]),0,1); return a+(b-a)*t[:,None]+(c-b)*u[:,None]
def leg_ang(p,J): # angle about the leg axis: 0 = outside seam, pi/2 = front, +-pi = inside
    s=np.where(p[:,0]>0,1,-1); A=np.where(p[:,0:1]>0,leg_axis(p[:,2],J,'R'),leg_axis(p[:,2],J,'L')); d=p-A; return np.arctan2(d[:,1]-.0,d[:,0]*s)
def leg_chart(r,J): a=leg_ang(r,J); return np.where(a>0,0,1)+np.where(r[:,0]>0,2,0)
def top(c,colliders,J,v,W):
    k=c['top']; i,f=sub(['helper-tights']); T=v[i]; n=normals(T,f); wt=W[i]; arms=wt[:,ARM].sum(1); e=k.get('ease',.02); es=k.get('sleeve',e*.8); hem=J['hips'][2]+k.get('hem',-.07); nz=J['neck'][2]+k.get('neck',.032); ndis=np.linalg.norm(T[:,:2]-J['neck'][:2],axis=1); nk=lerp(.22,1,ss(.070,.125,ndis)+(T[:,2]<J['armL'][2]-.02)).clip(0,1)
    o=obj('top',T+n*(lerp(e,es,ss(.3,.8,arms))*nk)[:,None],f,wt); waist=J['hips'][2]+.10; sk0=v[sub(['helper-skirt'])[0]]; zt=sk0[:,2].max(); ring=sk0[sk0[:,2]>zt-.05]; waist=min(waist,ring[:,2].max()-.012); long_=k.get('hem',-.07)<-.12
    arm=lambda V,o:getW(o)[:,ARM].sum(1)>.5
    lim=waist if long_ else hem
    cut(o,(0,0,lim),(0,0,-1),lambda V,o:~arm(V,o)); drop(o,lambda V,w:(V[:,2]<lim-.0005)&(w[:,ARM].sum(1)<.5))
    if long_:
        import bmesh; i2,f2=sub(['helper-skirt']); S_=v[i2]; n2=normals(S_,f2); wl=np.zeros((len(i2),len(BONES)),np.float32); z=S_[:,2]; q=ss(J['hips'][2]+.02,J['hips'][2]-.35,z)*.8; r_=ss(-.09,.09,S_[:,0]); wl[:,0]=1-q; wl[:,BI['thighR']]=q*r_; wl[:,BI['thighL']]=q*(1-r_)
        sk=obj('sk',S_+n2*(e+.004),f2,wl); cut(sk,(0,0,waist-.004),(0,0,1)); cut(sk,(0,0,hem),(0,0,-1)); V,_=arr(sk); print('skirt loop',round(waist,3),round(float(zt),3),sum(1 for q in V if abs(q[2]-(waist-.004))<.003)); wz=k.get('flare',.9); cx=np.array([0,V[:,1].mean()]); q=ss(waist,hem,V[:,2])[:,None]; V[:,:2]=cx+(V[:,:2]-cx)*lerp(1,wz,q); sk.data.vertices.foreach_set('co',V.astype(np.float32).ravel())
        bpy=bl(); bm=bmesh.new(); bm.from_mesh(o.data); a0=len(bm.verts); bm.from_mesh(sk.data); bm.verts.index_update(); bm.verts.ensure_lookup_table(); bm.edges.ensure_lookup_table()
        E=[e_ for e_ in bm.edges if e_.is_boundary and all(abs(x.co.z-(waist if x.index<a0 else waist-.004))<.003 for x in e_.verts) and all(abs(x.co.x)<.4 for x in e_.verts)]; E=[e_ for e_ in E if (e_.verts[0].index<a0)==(e_.verts[1].index<a0)]
        bmesh.ops.bridge_loops(bm,edges=E); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free(); bpy.data.objects.remove(sk)
    V,F=arr(o); w=getW(o); A=w[:,ARM].sum(1)
    V=convexify(V,A<.35,J['armL'][2]-.06,k.get('hull',.9)); o.data.vertices.foreach_set('co',V.astype(np.float32).ravel()); smooth_part(o,(A<.3)&(V[:,2]<J['armL'][2]-.05),8)
    # neckline: a tilted plane, near the neck only
    ax=J['neck'][:2]; cut(o,(0,J['neck'][1],nz),(0,k.get('tilt',.45),1),lambda V,o:np.linalg.norm(V[:,:2]-ax,axis=1)<.100); drop(o,lambda V,w:(V[:,2]>nz+.012-k.get('tilt',.45)*(V[:,1]-J['neck'][1]))&(np.linalg.norm(V[:,:2]-ax,axis=1)<.085))
    modify(o,'SUBSURF',levels=1,render_levels=1)
    if k.get('fine',1): modify(o,'SUBSURF',levels=1,render_levels=1)
    V,F=arr(o); w=getW(o); r=V.copy(); A=w[:,ARM].sum(1); pin=np.clip(1-(np.linalg.norm(V[:,:2]-ax,axis=1)-.080)/.035,0,1)*(V[:,2]>J['armL'][2])
    for s in 'LR':
        t=arm_t(V,J,s); on=(A>.5)&((V[:,0]>0)==(s=='R')); cz=k.get('cuff',1.94); pin=np.maximum(pin,np.where(on,np.clip((t-cz+.05)/.05,0,1),0)*k.get('cuffpin',1))
        if k.get('rib'): # tighten the cuff
            C=J['fore'+s]+(J['hand'+s]-J['fore'+s])*(t-1)[:,None]; q=np.where(on,ss(1.80,1.88,t),0)[:,None]*.45; V=V+(C-V)*q
    if k.get('rib') or k.get('hempin'):
        q=ss(hem+.05,hem+.03,V[:,2])*(A<.5); pin=np.maximum(pin,q); cx=np.array([0,V[A<.5][:,1].mean()]); V[:,:2]+=(cx-V[:,:2])*(q*k.get('hemtight',.07))[:,None]
    o.data.vertices.foreach_set('co',V.astype(np.float32).ravel()); cloth(o,colliders,pin,frames=k.get('frames',38),expand=k.get('slack',.06),mass=k.get('mass',.4),bend=k.get('bend',.9),stiff=k.get('stiff',12)); V,F=arr(o)
    if k['kind']=='puffer':
        n=normals(V,F); q,_=baffle(r,A,J); V=V+n*(np.sqrt(np.abs(np.sin(q*np.pi)))*.013*(.55+.45*ss(J['hips'][2]-.1,J['hips'][2],r[:,2])))[:,None]
    ch=np.where(A>.5,np.where(r[:,0]>0,2,4)+sleeve_side(r,J),(r[:,1]>J['armL'][1]+.005).astype(int)); o.data.vertices.foreach_set('co',V.astype(np.float32).ravel()); o.data.update()
    return Part('top',V,F,w,1,PAINT[k['kind']],3300,r=r,charts=ch,extra=dict(k=k,hem=hem,nz=nz)),o
def sleeve_side(p,J): # which half of the sleeve: seam runs along the inside and outside of the arm
    s=np.where(p[:,0]>0,1,-1); o=np.zeros(len(p),int)
    for sd,k in (('R',1),('L',-1)):
        t=arm_t(p,J,sd); C=J['arm'+sd]+(J['fore'+sd]-J['arm'+sd])*np.clip(t,0,1)[:,None]+(J['hand'+sd]-J['fore'+sd])*np.clip(t-1,0,2)[:,None]; o=np.where(s==k,(p[:,1]>C[:,1]).astype(int),o)
    return o
def baffle(r,A,J):
    ta=np.where(r[:,0]>0,arm_t(r,J,'R'),arm_t(r,J,'L')); q=np.where(A>.5,ta/.26,(r[:,2]-J['hips'][2])/.068); return q,ta
def neckline(P,J):
    e={}
    for q in P.f:
        for a,b in zip(q,q[1:]+q[:1]): k=(min(a,b),max(a,b)); e[k]=e.get(k,0)+1
    b=np.unique([i for k,n in e.items() if n==1 for i in k]); p=P.v[b]; c=J['neck']; p=p[(np.linalg.norm(p[:,:2]-c[:2],axis=1)<.16)&(p[:,2]>J['armL'][2]-.03)]; a=np.arctan2(p[:,0]-c[0],p[:,1]-c[1]); i=np.argsort(a); a,p=a[i],p[i]
    A=np.concatenate([a-2*np.pi,a,a+2*np.pi]); Q=np.concatenate([p,p,p]); return lambda th:np.stack([np.interp(np.mod(th+np.pi,2*np.pi)-np.pi,A,Q[:,j]) for j in range(3)],-1)   # angle 0 = front, + = right
def collar(c,P,J,neck,U=56):
    k=c['collar']; th=np.arange(U)/U*2*np.pi; from mathutils import Vector; from scipy.ndimage import gaussian_filter1d
    T=bvh(P.v,P.f); C=J['neck']; tilt=c['top'].get('tilt',.45); zr=C[2]+k.get('z',.012); rs=[]; gap=k.get('gap',.017)
    for a in th:
        d=np.array([np.sin(a),np.cos(a),0]); z=zr-tilt*np.cos(a)*.075; h=neck.ray_cast(Vector((C[0],C[1],z))+Vector(d)*.2,Vector(-d)); rs.append(min(.105,(np.array(h[0])-[C[0],C[1],z])@d if h[0] else .06)+gap)
    rs=gaussian_filter1d(np.array(rs),2.5,mode='wrap'); b=np.stack([C[0]+np.sin(th)*rs,C[1]+np.cos(th)*rs,zr-tilt*np.cos(th)*rs],1)
    rad=b-J['neck']; rad[:,2]=0; rad/=np.linalg.norm(rad,axis=1,keepdims=True); up=np.array([0,0,1.]); f=np.abs(np.mod(th+np.pi,2*np.pi)-np.pi)/np.pi # 0 front .. 1 back
    kind=k['kind']; h=k.get('h',.045); R=np.random.default_rng(3); wob=.5*np.interp(np.arange(U),np.arange(0,U+1,4),np.r_[(q:=R.normal(size=U//4)),q[:1]])[:,None]
    if kind=='stand': op=ss(0,.22,f)[:,None]; pr=[(.002,-.012),(-.004,.0),(-.010,h*.5),(-.008,h*.95),(-.004,h),(.001,h*.96),(.002,h*.45),(.006,-.006)]; pts=[b+rad*(dr+(1-op)*.012*(dz>0))+up*(dz*(lerp(.72,1,op))) for dr,dz in pr]
    elif kind=='fold': # shirt style collar folded down, points at the front
        op=ss(0,.10,f)[:,None]; pt=np.exp(-((f-.10)/.07)**2)[:,None]; fall=k.get('fall',.055); pr=[(.0,-.012),(-.006,.004),(-.012,h*.6),(-.011,h*.97),(-.005,h*1.06),(.004,h*.95),(.013,h*.45),(.020,h-fall-.006)]
        pts=[]
        for j,(dr,dz) in enumerate(pr): q=j/7; pts.append(b+rad*(dr+(.007*pt if j>5 else 0)+(1-op)*.016)+up*(dz*lerp(.62,1,op)-(.012*pt if j==7 else .004*pt if j==6 else 0)))
    elif kind=='hood': # hood lying down the back
        B=ss(.18,.62,f)[:,None]; Fz=1-B; pr=[(.0,-.014,.0,-.014),(-.012,.022,-.008,.02),(-.006,.055,-.003,.026),(.022,.078,.008,.028),(.058,.070,.020,.018),(.088,.030,.026,.014),(.098,-.030,.026,-.004),(.080,-.085,.022,-.016),(.040,-.105,.012,-.022),(.012,-.09,.004,-.018)]
        sc=k.get('size',1); pts=[b+rad*(r1*B*sc+r2*Fz+wob*.006*B*(j>2))+up*(z1*B*sc+z2*Fz+np.roll(wob,j*3)*.005*B)-np.array([0,1.,0])*0 for j,(r1,z1,r2,z2) in enumerate(pr)]
    elif kind=='rib': pr=[(.001,-.010),(-.003,.004),(-.005,.017),(-.001,.019),(.002,.008),(.004,-.006)]; pts=[b+rad*dr+up*dz for dr,dz in pr]
    elif kind=='scarf':
        pr=[]; pts=[]; R=np.random.default_rng(8); lum=np.interp(np.arange(U)*1.,np.arange(0,U+1,4),np.r_[(q:=R.normal(size=U//4)),q[:1]]); cb=b+up*.028
        for j in range(12): a=j/11*2*np.pi+.8*np.sin(th*2)+.0; rr=.030+.005*lum+.006*np.sin(a*3+th*2); pts.append(cb+rad*(np.cos(a)*rr*.9+.004)[:,None]+up*(np.sin(a)*rr*1.15)[:,None])
    V,F=grid(np.stack(pts,1)); W=nearW(V,P.v,P.W); hh=V[:,2]-J['neck'][2]; q=(.45*ss(0,.06,hh))[:,None]; W=W*(1-q); W[:,BI['neck']]+=q[:,0]; uu=np.repeat(th*.11,len(pts)); vv=np.tile(np.arange(len(pts))*.012,U)
    o=obj('collar',V,F,W,attrs=dict(cu=uu,cv=vv,cf=np.repeat(f,len(pts)))); modify(o,'SUBSURF',levels=2 if kind in('hood','scarf') else 1,render_levels=2); V,F=arr(o)
    return Part('collar',V,F,getW(o),k.get('region',1),PAINT[k.get('paint',c['top']['kind'])],k.get('tris',620 if kind in('hood','scarf') else 460),extra=dict(k=c['top'],collar=k,cu=attr(o,'cu'),cv=attr(o,'cv'),cf=attr(o,'cf'),hem=-9,nz=9),charts=None,lod=.2)
def shoes(c,J,v,W):
    k=c['shoes']; out=[]; body=v[:13380]; Wb=W[:13380]
    for s,sg in (('L',-1),('R',1)):
        m=(Wb[:,BI['foot'+s]]+Wb[:,BI['toe'+s]])>.6; q=body[m]; q=q[q[:,2]<.09]; d=J['toe'+s]-J['foot'+s]; d[2]=0; d/=np.linalg.norm(d); sd=np.array([d[1],-d[0],0.]); y=q@d; heel,toe=y.min()-.012,y.max()+.018; L=toe-heel; mid=J['foot'+s]@sd*.35+((q@sd).min()+(q@sd).max())/2*.65; sc=L/.29; O=d*heel+sd*mid; O[2]=0
        ns=22; al=24; S_=(1-np.cos(np.linspace(0,np.pi,ns)))/2; xs=[0,.05,.16,.36,.62,.82,.94,1]; wd=np.array([.006,.026,.034,.031,.047,.043,.028,.004])*k.get('wide',1)*sc; boot=k['kind']=='boot'; hh=([.060,.088,.096,.098,.078,.062,.050,.020] if boot else [.05,.078,.088,.086,.064,.050,.040,.016]); z0=.030 if boot else .022
        from scipy.interpolate import PchipInterpolator as PI; wf,hf=PI(xs,wd),PI(xs,np.array(hh)*sc); lift=lambda t:.012*ss(.70,1,t)
        bend=lambda t:-sg*.010*np.sin(np.pi*np.clip(t,0,1))**2 # slight inward curve
        P=[];sole=[]
        for t in S_:
            r=[]
            for a in np.linspace(0,2*np.pi,al,endpoint=False):
                x=np.cos(a);z=np.sin(a); xx=np.sign(x)*abs(x)**.85*wf(t); zz=(hf(t)*(z**.75) if z>0 else 0)
                if z>0: xx*=1-.28*ss(.3,1,zz/max(hf(t),1e-6))*(.6+.4*(t<.45))
                r.append(O+d*(t*L)+sd*(xx+bend(t))+np.array([0,0,z0*sc+lift(t)+zz-.004]))
            P.append(r)
        V,F=grid(np.array(P).transpose(1,0,2)); n1=len(V)
        # sole: outline ring pushed out, extruded to the ground
        N=40; tt=np.linspace(0,1,N//2+1); out_=[(t,1) for t in (1-np.cos(tt*np.pi))/2]+[(t,-1) for t in (1-np.cos(tt[1:-1][::-1]*np.pi))/2]; Q=[]
        for t,sd_ in out_:
            w=float(wf(t))+.0045; base_=O+d*(-.004+t*(L+.008))+sd*(sd_*w+bend(t)); l=float(lift(t)); gap=.007*np.exp(-((t-.40)/.07)**2) if boot else 0
            Q.append([base_*[1,1,0]+[0,0,l+gap],base_*[1,1,0]+[0,0,l+gap+.002]+(sd*sd_)*.002,base_*[1,1,0]+[0,0,l+z0*sc-.004],base_*[1,1,0]+[0,0,l+z0*sc]-sd*sd_*.003])
        Q=np.array(Q); V2,F2=grid(Q); c0=len(V2); V2=np.vstack([V2,Q[:,0].mean(0)+[0,0,.001]]); F2+=[(i*4,((i+1)%N)*4,c0) for i in range(N)]
        VV=np.vstack([V,V2]); FF=F+[tuple(a+n1 for a in f) for f in F2]; WW=np.zeros((len(VV),len(BONES)),np.float32); ty=((VV-O)@d)/L; q=ss(.58,.72,ty)*.95; WW[:,BI['foot'+s]]=1-q; WW[:,BI['toe'+s]]=q
        loc=np.stack([(VV-O)@sd,(VV-O)@d/L,VV[:,2]],1); tag=np.r_[np.zeros(n1),np.ones(len(V2))]
        out.append(Part('shoe'+s,VV,FF,WW,3,PAINT[k['kind']],560,r=loc,charts=np.where(tag>0,2+(VV[:,2]<.004+np.array([float(lift(t)) for t in np.clip(ty,0,1)])),0),dens=.85,lod=.14,extra=dict(tag=tag,k=k)))
    return out

# ---------- head ----------
def headcentre(J): return np.array([0,(J['head'][1]+J['eyeL'][1])/2-.030,J['eyeL'][2]+.030])
def hull_fn(hv,hf,C): # distance from the centre of the skull to the skin in a direction (ears ignored)
    T=bvh(hv,hf); from mathutils import Vector
    az=np.linspace(-np.pi,np.pi,97); el=np.linspace(-1.2,np.pi/2,50); R=np.zeros((97,50))
    for i,a in enumerate(az):
        for j,e in enumerate(el):
            d=Vector((math.sin(a)*math.cos(e),math.cos(a)*math.cos(e),math.sin(e))); h=T.ray_cast(Vector(C)+d*.5,-d); R[i,j]=(h[0]-Vector(C)).length if h[0] else .1
    ear=(np.abs(np.abs(az)-np.pi*.56)<.33); from scipy.ndimage import gaussian_filter
    for j,e in enumerate(el):
        if e<.12: ok=~ear; R[:,j]=np.interp(az,az[ok],R[ok,j])
    R=np.minimum(R,.135); R=gaussian_filter(R,[1.2,1.2],mode='nearest'); from scipy.interpolate import RegularGridInterpolator as G; g=G((az,el),R,bounds_error=False,fill_value=None)
    return lambda a,e:g(np.stack([np.mod(a+np.pi,2*np.pi)-np.pi,np.clip(e,-1.2,np.pi/2)],-1))
def dirv(a,e): return np.stack([np.sin(a)*np.cos(e),np.cos(a)*np.cos(e),np.sin(e)],-1)
def headgear(c,J,hull):
    k=c.get('hat'); 
    if not k: return []
    C=headcentre(J); U=64; az=np.arange(U)/U*2*np.pi; f=(1+np.cos(az))/2; b=(1-np.cos(az))/2; sidev=np.sin(az)**2; H=np.zeros(len(BONES)); H[BI['head']]=1
    def zline(zf,zs,zb): return zf*np.clip(np.cos(az),0,1)**2+zs*np.sin(az)**2+zb*np.clip(-np.cos(az),0,1)**2
    def atz(z,off): # point on the hull at height z (relative to C) in azimuth
        e=np.zeros(U)
        for _ in range(12): r=hull(az,e)+off; e=np.arcsin(np.clip(z/r,-.95,.95))
        return e
    if k['kind']=='cap':
        zl=zline(.036,.016,-.012); e0=atz(zl,.005); rows=[]; n=13
        for j in range(n):
            t=j/(n-1); e=e0+(np.pi/2-e0)*t; r=hull(az,e)+.0055+(.013*f**2+.003)*np.sin(np.pi*min(1,.12+t*.80))+.005*ss(.2,1,t); rows.append(C+dirv(az,e)*r[:,None])
        inner=C+dirv(az,e0+.10)*(hull(az,e0+.10)-.002)[:,None]; V,F=grid(np.stack([inner]+rows,1)); u=np.repeat(az,n+1); t=np.tile(np.r_[-.05,np.arange(n)/(n-1)],U)
        P1=Part('cap',V,F,np.tile(H,(len(V),1)),4,PAINT['cap'],560,charts=np.where(np.cos(u)>0,0,1),extra=dict(u=u,t=t,k=k),lod=.2)
        # peak
        N=23; M=7; a=np.linspace(-1.02,1.02,N); Q=np.zeros((N,M,2,3)); e1=np.interp(a,np.r_[az-2*np.pi,az],np.r_[e0,e0]); rr=hull(a,e1)+.006; root=C+dirv(a,e1)*rr[:,None]; rt=root[:,2].copy(); m_=N//2
        for j in range(M):
            t=j/(M-1); w=np.sqrt(np.clip(1-(a/1.06)**2,0,1)); p=root.copy(); p[:,1]+=.078*t*w**.8*k.get('peak',1); p[:,0]*=1-.03*t; p[:,2]=lerp(rt,rt[m_]+.004,min(1,t*1.2)*.75)-.020*t*t-.17*np.abs(p[:,0])**1.6*1.4*t
            Q[:,j,0]=p+[0,0,.0014]; Q[:,j,1]=p-[0,0,.0014]
        V1,F1=grid(Q[:,:,0],False); V2,F2=grid(Q[:,::-1,1],False); V=np.vstack([V1,V2]); F=F1+[tuple(x+len(V1) for x in q) for q in F2]; edge=[i*M+M-1 for i in range(N)]; low=[len(V1)+i*M for i in range(N)]; F+=[(edge[i],edge[i+1],low[i+1],low[i]) for i in range(N-1)]
        P2=Part('peak',V,F,np.tile(H,(len(V),1)),4,PAINT['cap'],300,charts=np.r_[np.zeros(len(V1),int),np.ones(len(V2),int)],extra=dict(u=np.r_[np.repeat(a,M),np.repeat(a,M)],t=np.r_[np.tile(np.arange(M)/(M-1),N),np.tile(np.arange(M)[::-1]/(M-1),N)]+2,k=k),lod=.2); return [P1,P2]
    if k['kind']=='beanie':
        zl=zline(.030,-.012,-.040)+.003*np.sin(az*3+1); e0=atz(zl,.008); cuff=k.get('cuff',.055); rows=[];ts=[]; prof=[(-.10,-.001),(0,.004),(.0,.011),(.35,.0135),(.75,.0135),(1.0,.0125),(1.06,.007)]
        for t,o in prof: e=atz(zl+cuff*t,.008); rows.append(C+dirv(az,e)*(hull(az,e)+o)[:,None]); ts.append(t)
        e1=atz(zl+cuff*1.05,.008); n=12
        for j in range(1,n+1):
            t=j/n; e=e1+(np.pi/2-e1)*t; sl=k.get('slouch',.018); r=hull(az,e)+.0075+sl*np.sin(np.pi*min(1,.25+t*.62))*(.5+.6*b)+.005*np.sin(az*4+t*5)*np.sin(np.pi*t)*.5; p=C+dirv(az,e)*r[:,None]; p[:,1]-=sl*.6*t*t; rows.append(p); ts.append(1.1+t)
        V,F=grid(np.stack(rows,1)); m=len(rows); u=np.repeat(az,m); t=np.tile(ts,U); o=obj('bn',V,F,np.tile(H,(len(V),1)),attrs=dict(u0=np.cos(u),u1=np.sin(u),t=t)); modify(o,'SUBSURF',levels=1,render_levels=1); V,F=arr(o); u=np.arctan2(attr(o,'u1'),attr(o,'u0')); t=attr(o,'t'); n_=normals(V,F); V=V+n_*(.0011*np.sin(u*46))[:,None]
        return [Part('beanie',V,F,np.tile(H,(len(V),1)),4,PAINT['knit'],760,charts=np.where(np.abs(np.mod(u+np.pi,2*np.pi)-np.pi)<np.pi/2,0,1)+np.where(t>1.03,2,0),extra=dict(u=u,t=t,k=k),lod=.17)]
    return []
def template(): # neutral head position of every base vertex, origin between the eyes, centimetres
    b=base()[0]; v=np.stack([-b[:,0],b[:,2],b[:,1]],1)*.1; return (v-[0,0,.7284])*100
def head_part(c,v,J,W):
    F=base()[2]['body']; vt=base()[1]; tm=template(); k=c.get('neckcut',J['neck'][2]-.045); wh=W[:,[BI['head'],BI['neck'],BI['lid']]].sum(1)
    fs=[]; inner=set()
    for q in F:
        uv=vt[[b for a,b in q]]; ids=[a for a,b in q]
        inn=uv[:,0].min()>.75 and uv[:,1].max()<.14   # lining of the mouth: keep the part next to the lips
        if inn: continue
        if (v[ids,2]<k).any() or (np.linalg.norm(v[ids][:,:2]-J['neck'][:2],axis=1)>.125).any() and v[ids,2].max()<J['neck'][2]+.05: continue
        if (wh[ids]+W[ids][:,BI['upper']]).min()<.35: continue
        fs.append((ids,uv))
    ids=np.unique([a for q,_ in fs for a in q]); mp={a:i for i,a in enumerate(ids)}
    o=obj('head',v[ids],[[mp[a] for a in q] for q,_ in fs],W[ids],attrs=dict(tx=tm[ids,0],ty=tm[ids,1],tz=tm[ids,2],inn=np.array([a in inner for a in ids],float))); m=o.data; L=m.uv_layers.new(name='uv'); L.data.foreach_set('uv',np.concatenate([u for _,u in fs]).astype(np.float32).ravel())
    return o
def mouth_lining(v,J,W): # dark pocket behind the lips, its own piece so it never bleeds onto the chin
    vt=base()[1]; fs=[[a for a,b in q] for q in base()[2]['body'] if vt[[b for a,b in q]][:,0].min()>.75 and vt[[b for a,b in q]][:,1].max()<.14 and v[[a for a,b in q],1].max()>J['eyeL'][1]-.004]
    ids=np.unique([a for q in fs for a in q]); mp={a:i for i,a in enumerate(ids)}; return Part('mouth',v[ids],[[mp[a] for a in q] for q in fs],W[ids],3,lambda x:(np.tile([.10,.045,.04],(len(x['p']),1)),np.full(len(x['p']),.7),np.zeros(len(x['p']))),90,charts=np.zeros(len(ids),int),dens=.5,lod=0)
def eyes(v,J,W):
    out=[]
    for s,g in (('L','helper-l-eye'),('R','helper-r-eye')):
        i,f=sub([g]); C=J['eye'+s]; ax=np.array([0,1.,0]); d=v[i]-C; r=np.linalg.norm(d,axis=1); front=v[i][np.argmax(v[i][:,1])]-C; front/=np.linalg.norm(front); R=np.median(r); U=20; rows=[] # clean round eyeball looking straight ahead
        for a in [.0,.12,.24,.36,.44,.52,.8,1.15,1.6]:
            bul=.0006*ss(.5,.2,a); rows.append([C+(np.array([math.cos(t)*math.sin(a),math.cos(a),math.sin(t)*math.sin(a)]))*(R+bul) for t in np.arange(U)/U*2*np.pi])
        V,F=grid(np.array(rows).transpose(1,0,2)); w=np.zeros((len(V),len(BONES)),np.float32); w[:,BI['eye'+s]]=1; d=(V-C)/np.linalg.norm(V-C,axis=1,keepdims=True)
        out.append(Part('eye'+s,V,[tuple(q) for q in F],w,6,PAINT['eye'],400,dens=1.8,charts=np.zeros(len(V),int),lod=.12,extra=dict(ang=np.arccos(np.clip(d[:,1],-1,1)),az=np.arctan2(d[:,2],d[:,0]))))
    return out
def hands(c,v,J,W):
    out=[];F=base()[2]['body']
    for s in 'LR':
        t=arm_t(v,J,s); hw=W[:,[BI[b+s] for b in('hand','fing','tip','thumb','fore')]].sum(1); fs=[[a for a,b in q] for q in F if all(hw[a]>.5 and t[a]>1.80 for a,_ in q)]; ids=np.unique(fs if fs else [0]); mp={a:i for i,a in enumerate(ids)}; V=v[ids]
        o=obj('hand',V,[[mp[a] for a in q] for q in fs],W[ids]); modify(o,'SUBSURF',levels=1,render_levels=1); V,f=arr(o); cen=J['fing'+s]; n=normals(V,f); side=(n[:,0]>0).astype(int)
        gl=c.get('gloves'); V=V+n*(.0016 if gl else 0); out.append(Part('hand'+s,V,f,getW(o),4 if gl else 0,PAINT['glove' if gl else 'hand'],720,charts=side,dens=1.0,lod=.12,extra=dict(side=n[:,0]*(1 if s=='R' else -1))))
    return out
# hair: flat strips that follow the skull, textured with painted strands (cell 'hair' of the atlas)
def hair(c,J,hull,hv,hf,parts):
    k=c.get('hair'); 
    if not k: return None,[]
    C=headcentre(J); R=np.random.default_rng(k.get('seed',5)); H=np.zeros(len(BONES),np.float32); H[BI['head']]=1; kind=k['kind']; st=[]; extra=[]; from mathutils import Vector
    body=[q for q in parts if q.name in('top','collar')]; T=[bvh(q.v,q.f) for q in body]
    front=k.get('front',.60) # elevation of the hairline at the forehead
    def lineEl(a): f=np.cos(a); return front*ss(.35,.8,f)+lerp(-.52,.02,ss(-.75,-.1,f))*(1-ss(.35,.8,f))+.12*np.exp(-((np.abs(a)-1.05)/.18)**2)
    def push(p,off):
        d=p-C; r=np.linalg.norm(d); a=math.atan2(d[0],d[1]); e=math.asin(max(-1,min(1,d[2]/r))); 
        if e>-1.0:
            q=float(hull(np.array([a]),np.array([e]))[0])+off
            if r<q: p=C+d/r*q
        for t in T:
            h=t.find_nearest(Vector(p))
            if h[0] is not None:
                s=(Vector(p)-h[0]).dot(h[1])
                if s<off*.6+.004 and h[3]<.08: p=np.array(h[0]+h[1]*(off*.6+.004))
        return p
    if kind=='curly': # solid mass with a broken edge of small curl cards
        vol=k.get('vol',.035); U,Vn=56,22; az=np.arange(U)/U*2*np.pi; rows=[]
        for j in range(Vn+1):
            t=j/Vn; e0=lineEl(az)-.05; e=e0+(np.pi/2-e0)*t; d=dirv(az,e); bump=fbm(d*1.,9,3,k.get('seed',1))-.5; o=vol*ss(0,.28,t)*(1+k.get('top',.2)*t)+bump*.35*vol+(fbm(d,26,2,7)-.5)*.010; rows.append(C+d*(hull(az,e)-.003+np.maximum(o,0)*ss(0,.05,t))[:,None])
        V,F=grid(np.stack(rows,1)); extra.append(Part('mass',V,F,np.tile(H,(len(V),1)),5,PAINT['curls'],900,charts=np.where(np.cos(np.repeat(az,Vn+1))>0,0,1),dens=.9,extra=dict(k=k),lod=.2)); n=normals(V,F)
        for i in R.choice(len(V),k.get('cards',190)):
            if i%(Vn+1)<1: continue
            p=V[i]; a=R.normal(size=3); a-=n[i]*(a@n[i])*.8; a/=np.linalg.norm(a); b=np.cross(n[i],a); w=.013+.010*R.random(); st.append(([p-a*w-n[i]*.002,p+n[i]*(.004+.006*R.random()),p+a*w-n[i]*.002],b*w,1))
    else:
        L=k.get('len',.2); N=k.get('n',170); layers=k.get('layers',3); part=k.get('part',.02); bun=C+np.array(k.get('bun',[0,-.125,.035])); sway=k.get('sway',.3)
        for i in range(N):
            lay=i%layers; a=R.uniform(-np.pi,np.pi); lo=float(lineEl(np.array([a]))[0]); top_=np.pi/2; e=math.asin(lerp(math.sin(lo+.02),1,R.random()**(1.25 if kind!='bun' else 1.6))); p=C+dirv(np.array([a]),np.array([e]))[0]*(float(hull(np.array([a]),np.array([e]))[0])+.002)
            if kind=='long' and p[1]>C[1]+.055 and e<front+.12: continue
            sd=1 if p[0]>part else -1; rad=(p-C)/np.linalg.norm(p-C); 
            if kind=='bun': dr=bun-p; ln=min(np.linalg.norm(dr)*1.15,.24)
            elif kind=='short': dr=np.array([sd*.9,.55*k.get('fwd',1),.15]) if e>.75 else np.array([sd*.1,-.35,-1.]); ln=L*R.uniform(.7,1.2)*(1 if e>.6 else .65)
            else:
                hz=np.array([rad[0],rad[1],0]); hz/=np.linalg.norm(hz)+1e-9; dr=lerp(hz*.55+np.array([0,-.12,-.8]),np.array([sd*.9,-.40-.5*R.random(),.05]),float(ss(.75,1.15,e))); fr_=float(ss(.0,.45,math.cos(a))); dr=lerp(dr,np.array([sd*1.,-.62,-.10]),fr_)
                ln=L*R.uniform(.82,1.08)*(1-.25*lay/layers*(kind=='bob'))
            dr=dr/np.linalg.norm(dr); segs=max(3,min(8,int(ln/.035)+2)); off0=[.004,.010,.017][lay%3]*k.get('vol',1); P=[p]; w=k.get('w',.016)*R.uniform(.75,1.25)
            for s_ in range(segs):
                q=P[-1]+dr*ln/segs; q=push(q,off0*min(1,(s_+1)*.6))
                if kind in('long','bob') and q[2]<C[2]+.055: # keep it out of the face
                    q[1]=min(q[1],C[1]+.042); need=.066*float(ss(-.03,.02,q[1]-C[1])); q[0]=sd*max(abs(q[0]),need); q=push(q,off0)
                P.append(q); dr=(q-P[-2]); dr/=np.linalg.norm(dr)+1e-9
                if kind in('long','bob'): dr=dr*.45+np.array([0,-.05,-1.])*.75+np.array([R.normal()*.05*sway,R.normal()*.05*sway,0])
                elif kind=='bun': dr=(bun-q); 
                else: dr=dr+np.array([0,0,-.35*(e<.75)])
                dr/=np.linalg.norm(dr)+1e-9
            P=np.array(P); nn=P[len(P)//2]-C; nn[2]*=.3; tdir=P[-1]-P[0]; b=np.cross(tdir,nn); b/=np.linalg.norm(b)+1e-9; st.append((P,b*w,0))
        if kind=='bun':
            U,Vn=24,14; rr=k.get('bunr',.042); a=np.arange(U)/U*2*np.pi; rows=[]
            for j in range(Vn): t=(j+.5)/Vn*np.pi; d=np.stack([np.cos(a)*np.sin(t),np.full(U,math.cos(t))*-1,np.sin(a)*np.sin(t)],-1); rows.append(bun+d*(rr*(1+.35*(fbm(d,2.3,2,4)-.5)+.12*np.sin(a*3+t*4)))[:,None])
            V,F=grid(np.stack(rows,1)); n0=len(V); V=np.vstack([V,V[::Vn].mean(0),V[Vn-1::Vn].mean(0)]); F+=[(i*Vn,((i+1)%U)*Vn,n0) for i in range(U)]+[(((i+1)%U)*Vn+Vn-1,i*Vn+Vn-1,n0+1) for i in range(U)]; extra.append(Part('mass',V,F,np.tile(H,(len(V),1)),5,PAINT['curls'],420,charts=(V[:,0]>0).astype(int),dens=.8,extra=dict(k=k),lod=.2))
    V=[];F=[];UV=[];lodF=[]
    for i,(P,b,cell) in enumerate(st):
        n=len(P); a=len(V); x0=R.integers(0,4)*.25
        for j,p in enumerate(P):
            t=j/(n-1); wt=1 if cell else (.55+.45*math.sin(min(1,t*2.2)*np.pi/2))*(1-.55*max(0,t-.55)/.45); V+=[p-b*wt,p+b*wt]; UV+=[(x0+.005,t,cell),(x0+.245,t,cell)]
        for j in range(n-1): q=(a+2*j,a+2*j+1,a+2*j+3,a+2*j+2); F.append(q); (i%3==0) and lodF.append(q)
    V=np.array(V); UV=np.array(UV); W=np.tile(H,(len(V),1)); z=V[:,2]
    if kind in('long',): q=ss(C[2]-.10,C[2]-.26,z)[:,None]; W=W*(1-q); W[:,BI['upper']]+=q[:,0]*.75; W[:,BI['neck']]+=q[:,0]*.25
    return dict(v=V,f=F,uv=UV,W=W,lod=lodF,k=k),extra
def scalp(c,J,hull,hv,hf): pass
# ---------- things carried ----------
def rbox(c,sz,p=5,U=28,Vn=16): # rounded box
    a=np.arange(U)/U*2*np.pi; rows=[]
    for j in range(Vn): t=-np.pi/2+np.pi*(j+.0)/(Vn-1); f=lambda x:np.sign(x)*np.abs(x)**(2/p); rows.append(np.stack([f(np.cos(a))*f(np.cos(t)+0*a)*sz[0]/2,f(np.sin(a))*f(np.cos(t)+0*a)*sz[1]/2,np.full(U,f(np.sin(t)))*sz[2]/2],-1))
    V,F=grid(np.stack(rows,1)); return V+c,F
def backpack(c,P,J):
    k=c.get('pack'); 
    if not k: return []
    out=[]; T=bvh(P.v,P.f); from mathutils import Vector; sh=J['armL'][2]; s=k.get('size',1); zc=sh-.175; hit=T.ray_cast(Vector((0,-1,zc)),Vector((0,1,0)))[0]; yb=hit[1]
    A,F=rbox(np.array([0,yb-.062*s,zc]),(.30*s,.155*s,.44*s)); A[:,1]+=.03*((A[:,2]-zc)/.22)**2*(A[:,1]>yb-.06); w1=1-.10*ss(zc,zc+.22,A[:,2]); A[:,0]*=w1; R=(fbm(A,9,3,2)-.5)*.018; n=normals(A,F); A=A+n*R[:,None]
    B,G=rbox(np.array([0,yb-.150*s,zc-.075]),(.245*s,.075*s,.24*s)); B+=normals(B,G)*((fbm(B,11,3,5)-.5)*.014)[:,None]
    V=np.vstack([A,B]); F=F+[tuple(x+len(A) for x in q) for q in G]; o=obj('pk',V,F,attrs=dict(tag=np.r_[np.zeros(len(A)),np.ones(len(B))])); modify(o,'SUBSURF',levels=1,render_levels=1); V,F=arr(o); W=np.zeros((len(V),len(BONES)),np.float32); q=ss(zc-.2,zc+.1,V[:,2]); W[:,BI['upper']]=q; W[:,BI['chest']]=1-q; nn=normals(V,F)
    out.append(Part('pack',V,F,W,4,PAINT['pack'],520,charts=np.where(nn[:,1]<-.35,0,np.where(nn[:,1]>.35,1,2)),dens=.75,extra=dict(tag=attr(o,'tag'),zc=zc,k=k),lod=.12))
    for sg in (-1,1): # straps: found by shooting rays at the coat
        pts=[]; cy=(J['armL'][1]); 
        for a in np.linspace(-.42*np.pi,1.02*np.pi,26): # from the upper back, over the shoulder, down the chest, back under the arm
            x=sg*(.088+.018*math.sin(max(0,min(1,(a/np.pi)))*np.pi)); cen=Vector((x,cy-.005,sh-.05)); d=Vector((0,-math.cos(a+np.pi/2-np.pi/2) if False else math.sin(a),math.cos(a))); h=T.ray_cast(cen+d*.6,-d); pts.append(np.array(h[0]+h[1]*.012) if h[0] else None)
        pts=[p for p in pts if p is not None and p[2]>sh-.24]; e=pts[-1]; 
        for t in (.33,.66,1): x=sg*lerp(abs(e[0]),.165,t); y=lerp(e[1],yb-.02,t); z=lerp(e[2],zc-.17,t); cen=Vector((0,cy,z)); d=Vector((x,y-cy,0)); d.normalize(); h=T.ray_cast(cen+d*.7,-d); pts.append(np.array(h[0]+h[1]*.012) if h[0] else np.array([x,y,z]))
        P_=np.array(pts); 
        for _ in range(2): P_[1:-1]=(P_[:-2]+2*P_[1:-1]+P_[2:])/4
        tn=np.gradient(P_,axis=0); tn/=np.linalg.norm(tn,axis=1,keepdims=True); up=np.array([np.array(T.find_nearest(Vector(p))[1]) for p in P_]); b=np.cross(tn,up); b/=np.linalg.norm(b,axis=1,keepdims=True); wd=np.interp(np.linspace(0,1,len(P_)),[0,.55,.75,1],[.030,.029,.013,.012])[:,None]
        ring=[P_-b*wd-up*.002,P_-b*wd*.92+up*.007,P_+b*wd*.92+up*.007,P_+b*wd-up*.002]; V,F=grid(np.stack(ring,0),False); W=nearW(V,P.v,P.W); out.append(Part('strap',V,F,W,4,PAINT['pack'],150,charts=np.zeros(len(V),int),dens=.6,extra=dict(tag=np.full(len(V),2.),zc=zc,k=k),lod=.25))
    return out
def glasses(c,J,hv,hf):
    if not c.get('glasses'): return []
    V=[];F=[]; eL,eR=J['eyeL'],J['eyeR']; T=bvh(hv,hf); from mathutils import Vector
    def tube(P,r,close=False):
        P=np.array(P); n=len(P); t=np.gradient(P,axis=0) if not close else np.roll(P,-1,0)-np.roll(P,1,0); t/=np.linalg.norm(t,axis=1,keepdims=True); u=np.cross(t,[0,1,.2]); bad=np.linalg.norm(u,axis=1)<.2; u[bad]=np.cross(t[bad],[1,0,0]); u/=np.linalg.norm(u,axis=1,keepdims=True); w=np.cross(t,u); a0=len(V); V.extend(np.stack([P+u*r,P+w*r,P-u*r,P-w*r],1).reshape(-1,3))
        for i in range(n if close else n-1):
            for j in range(4): a=i*4+j;b=((i+1)%n)*4+j;c_=((i+1)%n)*4+(j+1)%4;d=i*4+(j+1)%4; F.append(tuple(a0+x for x in(a,b,c_,d)))
    y=max(eL[1],eR[1])+.026
    for e,s in ((eL,-1),(eR,1)):
        a=np.arange(16)/16*2*np.pi; sq=lambda x:np.sign(x)*np.abs(x)**.75; tube(np.stack([e[0]+s*.002+.0245*sq(np.cos(a)),y-.10*(np.abs(e[0]+.024*np.cos(a))-.02)**2*20-.004*np.abs(np.cos(a)),e[2]-.003+.0185*sq(np.sin(a))],1),.0014,True)
        x=e[0]+s*.0265; ear=np.array([s*.0,J['head'][1]+.0,e[2]]); h=T.ray_cast(Vector((s*.3,e[1]-.075,e[2]+.010)),Vector((-s,0,0)))[0]; hx=abs(h[0])+.002 if h else .075; tube([[x,y-.004,e[2]+.006],[s*max(abs(x)+.004,hx*.97),y-.022,e[2]+.007],[s*hx,e[1]-.045,e[2]+.009],[s*(hx+.002),e[1]-.085,e[2]+.006],[s*(hx+.001),e[1]-.105,e[2]-.012]],.0014)
    tube([[eL[0]+.0215,y+.001,eL[2]+.004],[0,y+.004,eL[2]+.007],[eR[0]-.0215,y+.001,eR[2]+.004]],.0014)
    V=np.array(V); W=np.zeros((len(V),len(BONES)),np.float32); W[:,BI['head']]=1; return [Part('glasses',V,F,W,3,PAINT['frame'],9999,charts=np.zeros(len(V),int),dens=.4,lod=0)]

# ---------- painting. x: p bind position, r rest position, n normal, W weights, ao, J, plus extras. Returns sRGB, roughness, height (m) ----------
def grey(l): return np.repeat(np.clip(l,0,1)[:,None],3,1)
def folds(x,p=None): # small creases at the joints and across the cloth
    p=x['r'] if p is None else p; W=x['W']; j=0
    for s in 'LR': j=j+4*W[:,BI['arm'+s]]*W[:,BI['fore'+s]]+4*W[:,BI['thigh'+s]]*W[:,BI['shin'+s]]
    q=p*np.array([1,1,2.6]); a=1-np.abs(2*fbm(q+(fbm(p,9,2,3)[:,None]-.5)*.05,16,3,1)-1); return (a**3)*.0022*(.35+np.clip(j,0,1.3)),np.clip(j,0,1)
def dirt(x): z=x['p'][:,2]; return ss(.38,.02,z)*(.35+.65*fbm(x['p'],22,3,9))
def armparam(x):
    r=x['r']; J=x['J']; A=x['W'][:,ARM].sum(1); t=np.where(r[:,0]>0,arm_t(r,J,'R'),arm_t(r,J,'L')); return A,t
def cloth_base(x,tone=.74,var=.10,wrk=1): h,j=folds(x); n=fbm(x['r'],7,4,2)-.5; f=fbm(x['r'],55,3,6)-.5; l=tone+var*n*1.6+var*.8*f; l=l+(h/.0022-.35)*.05; l*=.62+.38*x['ao']; return l,h*wrk,j
def seam(l,h,d,w=.0035,depth=.0012,puck=None): m=line(d,w); e=line(np.abs(d)-w*1.7,w*.7); l=l*(1-.32*m)+.035*e; h=h-depth*m+depth*.6*e; return l,h
def stitch(l,d,s,w=.0016,per=.007): return l+line(d,w)*(np.sin(s/per*2*np.pi)>-.2)*.16
def p_denim(x):
    r,J=x['r'],x['J']; l,h,j=cloth_base(x,.60,.10,1.1); a=leg_ang(r,J); W=x['W']; zh,zk,za=J['hips'][2],J['shinL'][2],J['footL'][2]; z=r[:,2]; k=x['k']; fr=np.maximum(0,np.sin(a)); bk=np.maximum(0,-np.sin(a)); wash=k.get('wash',1)
    fade=fr**2*(.8*np.exp(-((z-lerp(zk,zh,.45))/.17)**2)+.55*np.exp(-((z-zk-.02)/.07)**2))+bk**2*(.6*np.exp(-((z-zh+.03)/.10)**2)+.25*np.exp(-((z-zk)/.1)**2)); l=l+wash*fade*.17*(.6+.8*fbm(r,14,3,4))
    wh=1-np.abs(2*fbm(r*np.array([.6,1,2.3])+np.stack([0*z,0*z,np.abs(r[:,0])*1.2],1),26,2,8)-1); l=l+wash*(wh**4)*fr*np.exp(-((z-zh+.07)/.05)**2)*.16; l=l+wash*(h/.0022).clip(0,1)**2*j*.05
    ax=np.abs(np.arctan2(np.sin(a),np.cos(a)));legr=.08; l,h=seam(l,h,ax*legr); l,h=seam(l,h,(np.pi-ax)*legr*(z<zh-.09)+(z>=zh-.09)*.1,.004,.0014); pk=fbm(r,90,2,2); l=l+line(ax*legr,.012)*(pk-.5)*.16
    hem=x['k'].get('hem',.035); l,h=seam(l,h,z-hem-.018-.004*np.sin(a*2)); l=l+ss(hem+.02,hem,z)*(.10*pk); X=np.abs(r[:,0]); body=ss(zh-.13,zh-.10,z)
    bx=np.maximum(np.abs(X-.088)-.058,np.maximum(z-(zh+.028),(zh-.105)-z-np.minimum(0,np.abs(X-.088)*.35-.02))); back=(x['n'][:,1]<-.05); l,h=np.where(back,seam(l,h,bx,.0035,.0016),np.stack([l,h])); h=h+np.where(back&(bx<0),.0012,0); l=np.where(back,stitch(l,bx+.006,X+z),l); l,h=np.where(back,seam(l,h,z-(zh+.045)-.12*(X-.05),.003),np.stack([l,h]))
    fx=np.hypot((X-.155)/.075,(z-(zh+.06))/.085)-1; l,h=np.where(~back,seam(l,h,fx*.075,.0035),np.stack([l,h])); l,h=np.where((~back)&(z>zh-.07),seam(l,h,r[:,0]-.002,.004),np.stack([l,h]))
    d=dirt(x); c=np.clip(l,0,1)[:,None]*np.array([1.0,1.0,1.0]); warm=ss(.62,.85,l)[:,None]*.05; c=c+warm*np.array([1.4,.9,0]); c=c*(1-.28*d[:,None])+np.array([.36,.31,.25])*.28*d[:,None]; return c,.93-.05*l,h+(fbm(r,260,2,3)-.5)*.0005
def p_slacks(x):
    r,J=x['r'],x['J']; l,h,j=cloth_base(x,.70,.06,.8); a=leg_ang(r,J); z=r[:,2]; ax=np.abs(np.arctan2(np.sin(a),np.cos(a))); l,h=seam(l,h,ax*.08,.003,.0008); l,h=seam(l,h,(np.pi-ax)*.08,.003,.0008); cr=np.abs(ax-np.pi/2)*.08; h=h+line(cr,.006)*.0009*x['k'].get('crease',.6); hem=x['k'].get('hem',.035); l,h=seam(l,h,z-hem-.03,.002,.0005); zh=J['hips'][2]; back=x['n'][:,1]<0; X=np.abs(r[:,0]); l,h=np.where(back&(np.abs(X-.09)<.06),seam(l,h,z-zh-.015,.004,.0015),np.stack([l,h])); f=(X-.17)+(z-zh-.02)*.35; l,h=np.where(~back&(z>zh-.08),seam(l,h,f,.004),np.stack([l,h])); d=dirt(x)[:,None]; return grey(l)*(1-.22*d)+np.array([.38,.33,.27])*.22*d,np.full(len(l),.9),h
def p_knitleg(x): r=x['r']; l,h,j=cloth_base(x,.66,.05,1.0); a=leg_ang(r,x['J']); l,h=seam(l,h,(np.pi-np.abs(a))*.08,.002,.0005); d=dirt(x)[:,None]; return grey(l)*(1-.15*d)+.35*.15*d,np.full(len(l),.88),h
def topcommon(x,l,h,j,zip_=True,yoke=True,pockets='hand',hemw=.045,cuffw=.09,st=.5):
    r,J,k=x['r'],x['J'],x['k']; z=r[:,2]; X=r[:,0]; A,t=armparam(x); tor=A<.5; fr=x['n'][:,1]>0; sh=J['armL'][2]; hem=x['hem']; col=x.get('cu') is not None; armh=np.abs(A-.5)
    if col: return l,h
    l,h=seam(l,h,(A-.5)*.09,.0045,.0016)
    s=np.where(X>0,1,-1); sd=np.abs(r[:,1]-(J['armL'][1]+.0)); side=tor&(np.abs(X)>.12)&(z<sh-.10); l,h=np.where(side,seam(l,h,sd,.0035,.001),np.stack([l,h]))
    if yoke: y=sh-.085+.0*X; l,h=np.where(tor&~fr,seam(l,h,z-y-.02,.0035),np.stack([l,h])); l=np.where(tor&~fr,stitch(l,z-y-.012,X),l); l,h=np.where(tor&fr,seam(l,h,z-(sh-.035)+np.abs(X)*.25,.003),np.stack([l,h]))
    if hemw: l,h=np.where(tor,seam(l,h,z-hem-hemw,.0035),np.stack([l,h])); l,h=np.where(~tor,seam(l,h,(t-(1.94-cuffw*4))*.25,.0035),np.stack([l,h]))
    if zip_:
        zz=np.abs(X); m=tor&fr; pl=line(zz,.010); teeth=(np.sin(z/.0042*np.pi)>0); l=np.where(m,lerp(l,.30+.22*teeth*(zz<.0035),line(zz,.0055)*.9),l); l,h=np.where(m,seam(l,h,zz-.016,.003,.0012),np.stack([l,h])); h=np.where(m,h+.0014*ss(.018,.015,zz)*(1-line(zz,.006)),h); l=np.where(m,stitch(l,zz-.021,z),l)
    if 'chest' in pockets:
        for cx in (-.092,.092):
            b=np.maximum(np.abs(X-cx)-.052,np.abs(z-(sh-.145))-.062); m=tor&fr; l,h=np.where(m,seam(l,h,b,.0035,.0014),np.stack([l,h])); h=np.where(m&(b<0),h+.0016,h); l=np.where(m,stitch(l,b+.006,X+z),l); fl=z-(sh-.145+.022); l,h=np.where(m&(np.abs(X-cx)<.052),seam(l,h,fl,.005,.002),np.stack([l,h]))
    if 'hand' in pockets:
        for cx in (-1,1): q=(cx*X-.115)-(z-(hem+.17))*.28; m=tor&fr&(np.abs(z-(hem+.17))<.075); l=np.where(m,l-.30*line(q,.006),l); h=np.where(m,h-.0022*line(q,.006)+.0012*line(q-.012,.012),h); l=np.where(m,stitch(l,np.abs(q-.006)-.012,z),l)
    if 'flap' in pockets:
        for cx in (-1,1): b=np.maximum(np.abs(cx*X-.115)-.07,np.abs(z-(x['J']['hips'][2]-.035))-.026); m=tor&fr; l,h=np.where(m,seam(l,h,b,.0045,.002),np.stack([l,h])); h=np.where(m&(b<0),h+.002,h)
    return l,h
def grime(x,l,amt=.12):
    A,t=armparam(x) if x.get('cu') is None else (np.zeros(len(l)),np.zeros(len(l))); r=x['r']; g=ss(1.75,1.95,t)*(A>.5)*.8+(A<.5)*np.exp(-((r[:,2]-x['hem']-.12)/.09)**2)*.45*(x['n'][:,1]>0); return l*(1-amt*g*(.4+1.1*fbm(r,18,3,12)))
def p_canvas(x):
    l,h,j=cloth_base(x,.62,.12,1.25); h0=h; l,h=topcommon(x,l,h,j,pockets='chest hand'); wear=(h0/.0022).clip(0,1)**2; l=l+wear*(.05+.05*j)*fbm(x['r'],30,2,5)*1.4; l=l+(fbm(x['r'],120,2,1)-.5)*.10; l=grime(x,l,.22); c=grey(l)+np.array([.015,.004,-.015])*wear[:,None]; return c,np.full(len(l),.95),h+(fbm(x['r'],300,2,3)-.5)*.0004
def p_shell(x): l,h,j=cloth_base(x,.70,.06,1.0); l,h=topcommon(x,l,h,j,pockets='chest hand' if x['k'].get('chest') else 'hand'); l=grime(x,l,.10); return grey(l),np.full(len(l),.62),h
def ribs(x,l,h):
    r=x['r']; A,t=armparam(x); w=ss(1.80,1.82,t)*(A>.5)+(A<.5)*ss(x['hem']+.058,x['hem']+.052,r[:,2]); J=x['J']; a=np.where(A>.5,np.arctan2(r[:,1]-J['handR'][1],np.abs(r[:,0])-J['handR'][0]-0)*.034,np.arctan2(r[:,0],r[:,1]-J['chest'][1])*.15); s=np.sin(a/.0065*2*np.pi); return l*(1-.10*w*(s<0))-.03*w,h+.0009*w*s
def p_fleece(x): # hoodie, sweatshirt
    l,h,j=cloth_base(x,.72,.07,1.15); r=x['r']; J=x['J']
    if x.get('cu') is None:
        l,h=topcommon(x,l,h,j,zip_=x['k'].get('zip',False),yoke=False,pockets='',hemw=.055,cuffw=.0); l,h=ribs(x,l,h); X=np.abs(r[:,0]); z=r[:,2]-x['hem']; b=np.maximum(np.maximum(X-.155+np.maximum(0,z-.13)*.75,z-.235),.06-z); m=(x['W'][:,ARM].sum(1)<.5)&(x['n'][:,1]>0); l,h=np.where(m,seam(l,h,b,.0045,.0022),np.stack([l,h])); h=np.where(m&(b<0),h+.002,h)
    l=l+(fbm(r,240,2,3)-.5)*.10*x['k'].get('heather',1); return grey(l),np.full(len(l),.97),h
def p_puffer(x):
    r=x['r']; l,h,j=cloth_base(x,.70,.05,.4); A=x['W'][:,ARM].sum(1)
    if x.get('cu') is None:
        q,t=baffle(r,A,x['J']); d=np.abs(q-np.round(q))*np.where(A>.5,.07,.068); l=l*(1-.38*line(d,.0045)); h=h-line(d,.005)*.0014; pu=1-np.abs(2*fbm(r*np.array([2.6,2.6,.5]),34,2,5)-1); h=h+pu**2*.0026*np.exp(-d/.012); l=l+(pu**3)*.05*np.exp(-d/.014); l,h=topcommon(x,l,h,j,yoke=False,pockets='hand',hemw=0)
    return grey(grime(x,l,.10)),np.full(len(l),.48)+.1*fbm(r,20,2),h
def p_wool(x):
    l,h,j=cloth_base(x,.68,.06,.7); r=x['r']; J=x['J']; l=l+(fbm(r,170,2,2)-.5)*.16
    if x.get('cu') is None:
        l,h=topcommon(x,l,h,j,zip_=False,yoke=False,pockets='flap',hemw=0); X=r[:,0]; z=r[:,2]; fr=(x['n'][:,1]>0)&(x['W'][:,ARM].sum(1)<.5); e=X-.035; l=np.where(fr,l-.22*line(e,.006)-.10*ss(.0,.02,e)*ss(.035,.0,e)*0,l); h=np.where(fr,h+.0022*ss(.003,-.003,e)*(X>-.2),h)
        for i in range(4): bz=J['armL'][2]-.13-.115*i; d=np.hypot(X-.012,z-bz); m=fr&(d<.0115); l=np.where(m,.22+.25*ss(.006,.010,d),l); h=np.where(m,h+.003*ss(.0118,.008,d),h); l=np.where(fr,l-.12*np.exp(-((d-.013)/.003)**2),l)
    return grey(l),np.full(len(l),.96),h
def p_cord(x): l,h,j=cloth_base(x,.62,.08,.6); w=np.sin(x['cu']/.0055*2*np.pi); l=l*(1+.12*w); return grey(l),np.full(len(l),.95),h+.0007*w
def p_knit(x):
    l,h,j=cloth_base(x,.68,.06,.5); 
    if 'u' in x: w=np.sin(x['u']*46); v=np.sin(x['t']*95+w*1.2)
    else: w=np.sin(x['cu']/.009*2*np.pi) if x.get('cu') is not None else 0*l; v=np.sin(x['cv']/.007*2*np.pi) if x.get('cv') is not None else 0*l
    l=l*(1+.10*w+.06*v); l=l+(fbm(x['p'],300,2,2)-.5)*.12
    if 't' in x: l=l*(1-.30*line(x['t']-1.05,.03))
    return grey(l),np.full(len(l),.98),h+.0008*w+.0004*v
def p_cap(x):
    u,t=x['u'],x['t']; p=x['p']; l,h,j=cloth_base(x,.66,.08,.6); peak=t>1.5; d=np.abs(np.mod(u/(np.pi/3)+.5,1)-.5)*np.pi/3*.10*(1-np.clip(t,0,1)*.9); l1,h1=seam(l,h,d,.003,.0012); l1=stitch(l1,d-.005,t*.15); eye=np.hypot((np.mod(u/(np.pi/3),1)-.5)*.10*(1-.75*np.clip(t,0,1))*1.0,(t-.72)*.13); l1=np.where(eye<.004,.25,l1)
    tt=t-2; l2=stitch(l,np.mod(tt,.125)*.07-.004,u*.09,.0022); l2=l2+ss(.90,1,tt)*(.10*fbm(p,70,2,1)); l=np.where(peak,l2,l1); h=np.where(peak,h,h1); b=np.cos(u); op=(~peak)&(b<-.90); arc=np.hypot(np.sin(u)*.095/.040,(t*.13)/.034)-1; l=np.where(op,lerp(l,.16,ss(.03,-.02,arc)*(t*.13>.012)),l); l=np.where(op&(np.abs(arc)<.09),l+.05,l); l=l*(1-.18*ss(.22,0,np.clip(t,0,1))*fbm(p,25,2,3)*(~peak)); return grey(l),np.full(len(l),.93),h+(fbm(p,320,1,1)-.5)*.0003
def p_boot(x):
    r=x['r']; X,y,z=r[:,0],r[:,1],r[:,2]; n=fbm(x['p'],28,4,3); f=fbm(x['p'],140,2,5); sole=x['tag']>.5; l=.34+.16*(n-.5)+.10*(f-.5); up=x['n'][:,2]; tz=y; toe=ss(.80,.92,y); l=l+toe*.05*(n>.5); h=(f-.5)*.0005+(1-np.abs(2*fbm(x['p']*np.array([1,1,1.]),45,2,1)-1))**3*.0012*np.exp(-((y-.66)/.07)**2)
    m=~sole; l,h=np.where(m,seam(l,h,(y-.80+.25*X*0)*.29,.003,.0014),np.stack([l,h])); l,h=np.where(m,seam(l,h,(y-.30-z*.6)*.29,.003,.0012),np.stack([l,h])); lac=(np.abs(X-0)<.021)&(up>.25)&(y>.34)&(y<.74)&m; l=np.where(lac,.20,l); lz=np.abs(np.mod(y/.052,1)-.5)*.052*.29; l=np.where(lac&(lz<.0028),.62+.1*f,l); h=np.where(lac&(lz<.0035),h+.002,h)
    col=np.stack([l*1.12,l*.86,l*.62],1); sc=np.stack([.17+.08*n]*3,1)*np.array([1,.95,.88]); w=x['p'][:,2]; sc=np.where(((np.sin(y*260)>0)&(z<.014))[:,None],sc*.6,sc); col=np.where(sole[:,None],sc,col); d=(ss(.11,.0,w)*(.45+.75*n))[:,None]*.42; salt=(np.exp(-((z-.05)/.012)**2)*ss(.45,.7,fbm(x['p'],24,3,8)))[:,None]*.35; col=lerp(col,np.array([.40,.35,.29]),np.clip(d,0,1)); col=lerp(col,np.array([.66,.64,.60]),salt*(~sole)[:,None]); return col*(.55+.45*x['ao'][:,None]),.72+.2*d[:,0],h
def p_sneaker(x):
    r=x['r']; X,y,z=r[:,0],r[:,1],r[:,2]; n=fbm(x['p'],28,4,3); f=fbm(x['p'],160,2,5); sole=x['tag']>.5; k=x['k']; a=np.array(k.get('color',[.24,.25,.27])); l=1+.14*(n-.5)+.12*(f-.5); h=(f-.5)*.0004; m=~sole; col=a*l[:,None]; ov=(m&((y<.24)|(y>.86)|((z<.05)&(y<.9)))); col=np.where(ov[:,None],col*k.get('ov',.72),col); up=x['n'][:,2]; lac=(np.abs(X)<.019)&(up>.25)&(y>.36)&(y<.74)&m; lz=np.abs(np.mod(y/.048,1)-.5)*.048*.29; col=np.where(lac[:,None],a*.7,col); col=np.where((lac&(lz<.003))[:,None],np.array(k.get('lace',[.80,.79,.76]))*(.85+.2*f)[:,None],col); h=np.where(lac&(lz<.0035),h+.0018,h); sc=np.array(k.get('sole',[.76,.75,.71]))*(.90+.2*n)[:,None]; sc=np.where((np.abs(z-.013)<.0016)[:,None],sc*.7,sc); col=np.where(sole[:,None],sc,col); d=(ss(.07,.0,x['p'][:,2])*(.35+.8*n))[:,None]*.45; col=lerp(col,np.array([.40,.36,.30]),np.clip(d,0,1)); return col*(.55+.45*x['ao'][:,None]),np.full(len(l),.85),h
def p_pack(x):
    p=x['p']; l,h,j=cloth_base({**x,'r':p},.62,.08,.9); tg=x['tag']; z=p[:,2]-x['zc']; bk=x['n'][:,1]<-.2; X=p[:,0]; m=(tg<.5); zp=np.abs(z-(.15-np.minimum(0,.10-np.abs(X))*-1.1)); l=np.where(m,l-.30*line(zp,.007),l); h=np.where(m,h-.001*line(zp,.007)+.0012*line(zp-.010,.008),h); m2=(tg>.5)&(tg<1.5); zq=np.abs(z-.012); l=np.where(m2,l-.30*line(zq,.007),l); l=np.where((tg>1.5),stitch(l,np.mod(np.abs(X),.0),z)*.92,l); l=l+(fbm(p,260,1,2)-.5)*.10; return grey(l*(1-.2*ss(0,-.22,z)*fbm(p,20,3,3))),np.full(len(l),.85),h
def p_frame(x): n=len(x['p']); return np.tile([.06,.05,.05],(n,1)),np.full(n,.35),np.zeros(n)
def p_eye(x):
    a,z=x['ang'],x['az']; c=x['c']; ir=np.array(c.get('iris',[.20,.12,.07])); R=.42; st=vnoise(np.stack([z*9,a*3,0*a],1)); st2=vnoise(np.stack([z*22,a*2,0*a+3],1)); i=ir*(.55+.75*st+.35*(st2-.5))[:,None]*(1+.5*np.exp(-((a-.21)/.05)**2))[:,None]; i=i*(1-.75*ss(R-.09,R,a))[:,None]; sc=np.array([.70,.655,.61])*(1-.30*ss(.6,1.2,a))[:,None]; v=1-np.abs(2*vnoise(np.stack([z*5,a*4,0*a],1))-1); sc=sc-np.array([0,.10,.10])*(v**8*ss(.6,1.,a))[:,None]; col=lerp(sc,i,ss(R+.025,R-.025,a)[:,None]); col=col*(1-ss(.155,.13,a))[:,None]+.012; sh=.35+.65*x['ao']; up=np.sin(z)*np.sin(a); sh=sh*(1-.45*ss(.10,.42,up)); return col*sh[:,None],np.full(len(a),.10),np.zeros(len(a))
def skinbase(x,base_,p,mott=1):
    b=np.array(base_); n=fbm(p,9,4,3)-.5; f=fbm(p,60,3,5)-.5; m=fbm(p,140,2,8)-.5; l=1+mott*(.10*n+.09*f+.08*m); c=b*l[:,None]; c[:,0]+=mott*.02*n; return c
def p_hand(x):
    c=x['c']; p=x['p']; s=c['skin']; col=skinbase(x,s,p); dark=sum(s)/3<.45; pal=ss(.15,-.35,x['side'])[:,None]; pc=np.array(s)*(1.45 if dark else 1.04)+(np.array([.10,.05,.04]) if dark else np.array([.05,-.02,-.02])); col=lerp(col,pc,pal*.8); W=x['W']; k=sum(4*W[:,BI['fing'+q]]*W[:,BI['tip'+q]]+3*W[:,BI['hand'+q]]*W[:,BI['fing'+q]] for q in 'LR'); k=np.clip(k,0,1); q=p*np.array([1,1,3.]); w=1-np.abs(2*fbm(q,60,2,2)-1); h=-.0007*(w**4)*(.3+k)+(fbm(p,300,2,1)-.5)*.0002; kk=(k*(1-pal[:,0]))[:,None]; col=col*(1-.18*kk*(w[:,None]**2)) if dark else col+kk*np.array([.05,-.03,-.03]); return col*(.50+.50*x['ao'][:,None]),np.full(len(p),.62),h
def p_glove(x): l,h,j=cloth_base({**x,'r':x['p']},.62,.08,.8); return grey(l+(fbm(x['p'],260,2,1)-.5)*.12),np.full(len(l),.92),h
def p_curls(x): p=x['p']; hc=np.array(x['c']['hairc']); a=1-np.abs(2*fbm(p,75,2,3)-1); b=fbm(p,190,2,4); h=(a**2)*.004+(b-.5)*.003; l=.45+.75*a*b*1.5; return hc*l[:,None]*(.4+.6*x['ao'][:,None]),np.full(len(p),.75),h
def p_head(x):
    c=x['c']; T=x['tm']; X,Y,Z=T[:,0],T[:,1],T[:,2]; ax=np.abs(X); s=np.array(c['skin']); dark=1-ss(.35,.62,s.mean()); old=float(ss(38,68,c['age'])); male=c['gender']; col=skinbase(x,s,T*.01,1.0); G=lambda dx,dy,dz,a,b,e:np.exp(-(((ax-dx)/a)**2+((Y-dy)/e)**2+((Z-dz)/b)**2)); g2=lambda dx,dz,a,b:np.exp(-(((ax-dx)/a)**2+((Z-dz)/b)**2))*ss(7,10,Y)
    red=.55*g2(4.6,-3.2,1.9,1.7)+.8*g2(0,-3.3,1.5,1.2)+.35*g2(0,-9.5,1.8,1.2)+.5*np.exp(-((ax-8)/1.3)**2)*np.exp(-((Z+1.8)/3)**2)*(Y<8); col=col+(red*(.6+.8*fbm(T,.8,3,4)))[:,None]*lerp(np.array([.055,-.030,-.030]),np.array([.020,-.006,-.008]),dark)*c.get('ruddy',1)
    sock=g2(3.1,-1.3,1.7,.85)*.8+g2(1.9,.1,.9,1.2)*.6+g2(3.2,1.1,1.8,.6)*.45; col=col*(1-sock[:,None]*lerp(np.array([.10,.17,.13]),np.array([.24,.24,.20]),dark)*(1+.4*old))
    fore=np.exp(-((Z-4)/2.6)**2)*ss(8,11,Y); col=col*(1-.07*dark*(fore-.4*g2(4.4,-2.6,1.6,1.4))[:,None])
    # lips
    lx=np.clip(ax/2.5,0,1.2); up=-6.72+(.98+.16*np.exp(-((ax-.75)/.45)**2)-.18*np.exp(-(ax/.35)**2))*np.clip(1-lx**2.2,0,1)**.8; lo=-6.75-(1.18)*np.clip(1-lx**2.4,0,1)**.7; lip=ss(-.10,.12,np.minimum(up-Z,Z-lo))*(ax<2.6)*(Y>11.); lc=lerp(np.array([s[0]*.86+.03,s[1]*.66,s[2]*.68]),np.array([s[0]*.92+.04,s[1]*.74+.01,s[2]*.80+.02]),dark)*(1+.14*ss(-6.9,-7.6,Z)*dark)[:,None]; col=lerp(col,lc*(1+.10*(fbm(T*np.array([4,1,.6]),1.6,2,2)-.5))[:,None],(lip*c.get('lip',.75))[:,None]); ml=line(Z+6.76-.03*lx,.16)*(ax<2.5)*(Y>10.5); col=col*(1-.55*ml[:,None])
    # lash line, brows
    ey=(ax-3.15)/1.18; lid=.50*np.clip(1-ey**2,0,1)**.6; ul=line(Z-lid-.06,.12)*(np.abs(ey)<1.05)*(Y>11.3); ll=line(Z+.42*np.clip(1-ey**2,0,1)**.6+.05,.10)*(np.abs(ey)<1.02)*(Y>11.3); lash=.80 if male<.5 else .55; col=col*(1-lash*ul[:,None])*(1-.30*ll[:,None])
    hc=np.array(c['hairc']); bc=np.array(c.get('browc',hc*.8)); bx=(ax-1.35)/3.95; bz=1.92+.62*np.sin(np.clip(bx,0,1)*np.pi*.70)-.28*np.clip(bx,0,1); bw=lerp(.40,.14,np.clip(bx,0,1))*c.get('brow',1); sa=fbm(np.stack([ax*1.1-Z*.9,Z*.5,Y*0],1)*np.array([6,1.5,1]),1.0,3,6); sb=vnoise(np.stack([(ax*.75-Z*1.1)*7,(Z*.6+ax*.4)*1.2,0*Z],1)); bd=ss(1.35,.15,np.abs(Z-bz)/bw)*ss(-.10,.16,bx)*ss(1.04,.80,bx)*(Y>9); br=np.clip(bd*(.30+.85*sb),0,1)*.80; col=lerp(col,bc,br[:,None])
    h=(fbm(T,9,2,3)-.5)*.00013*(1+g2(2.8,-2.8,3,2.2)); st=fbm(T,14,2,9)
    # beard
    hairy=np.zeros(len(X)); k=c.get('beard')
    if k:
        jaw=ss(-5.0,-6.4,Z+.34*np.maximum(0,ax-3.2)*-1.0)*ss(-14.,-12.,Z+.10*(12-Y))*(Y>3.2); cheek=ss(-3.0,-5.4,Z-(ax-6.0)*1.6)*ss(3.6,5.2,ax)*ss(3.0,4.2,Y)*ss(-11.8,-10,Z); mus=ss(-4.75,-5.15,Z)*ss(-6.55,-6.15,Z-.10*ax)*ss(3.3,2.6,ax)*(Y>11); chin=ss(-7.9,-8.5,Z)*ss(3.4,2.6,ax)*ss(-13,-11.6,Z)*(Y>8.); g=ss(3.2,2.5,ax)*ss(2.2,2.8,ax)*ss(-4.9,-5.6,Z)*ss(-9.5,-8.6,Z)*(Y>10)
        style=k['style']; m=np.maximum(np.maximum(jaw,cheek),mus) if style=='full' else np.maximum(np.maximum(mus,chin),g) if style=='goatee' else mus; m=m*(1-lip)*(1-.7*np.exp(-(((ax-.0)/.5)**2+((Z+8.05)/.25)**2))); m=np.clip(m+(fbm(T,2.2,3,7)-.5)*.7*m,0,1)*ss(0,.55,m); d=k.get('d',.8); fib=.55*vnoise(T*np.array([11,11,7]))+.45*vnoise(T*np.array([21,21,13])+3); a=np.clip(m*(.45+.75*fib)*d*1.3,0,1); hairy=a; gb=np.array(k.get('color',hc)); gn=(vnoise(T*13+5)>1-k.get('grey',0))[:,None]; bcol=np.where(gn,np.array([.62,.60,.57]),gb); col=lerp(col,bcol*(.7+.5*fib[:,None]),a[:,None]*.93); h=h+a*(fib-.3)*.0009*k.get('len',1)
        if style!='full' or d<.6: pass
    elif male>.5: sh=ss(-4.6,-6.3,Z+.0*ax)*(Y>4)*ss(-12,-10.4,Z)*(1-lip); sh=np.maximum(sh,ss(-2.8,-4.5,Z+(ax-6)*.8)*(ax>4.8)*(Y>4.5)*ss(-12,-10,Z)); col=lerp(col,s*.72+np.array([-.02,.0,.02]),(sh*(.18+.25*st)*c.get('stubble',.6))[:,None])
    # scalp hair painted under the strips, faded at the edge
    k=c.get('scalp')
    if k:
        fr=k.get('front',6.4); sa_=np.arctan2(ax,Y)*8.5; pw=2.7-.25*min(3,max(0,k.get('temple',0))); face=(((sa_/8.7)**pw+(np.maximum(0,Z+1.5)/(fr+1.5))**pw)**(1/pw)-1)*7; back=np.minimum(sa_-12.2,Z+6.4+.0*Y); hl=Z-np.where(Z>k.get('sideb',-1.6),face,back); edge=(fbm(T,2.6,3,3)-.5)*1.1; f=k.get('fade',.8); earm=ss(1.3,.8,np.hypot((sa_-10.9)/1.9,(Z+1.9)/2.9))*(ax>6.4); a=ss(-f,f,Z-hl+edge)*(1-earm); low=ss(-5,3.5,Z); fd=k.get('skinfade',0); a=a*lerp(1,lerp(.25,1,low),fd)
        cr=k.get('crown',0); a=a*(1-cr*ss(5.2,8.0,Z+.0*Y)*ss(1.5,6.0,Z)); fib=vnoise(np.stack([X*8,Y*8,Z*8],1)); col=lerp(col,hc*(.65+.55*fib)[:,None],(a*k.get('d',.95)*(.75+.35*fib)).clip(0,1)[:,None]); h=h+a*(fib-.5)*.0008; hairy=np.maximum(hairy,a)
    # age: lines and spots
    if old>.05 or c.get('lines'):
        o=max(old,c.get('lines',0)); w=0
        for i,zf in enumerate((3.9,4.8,5.7)): w=w+line(Z-zf-.16*np.sin(X*.9+i)-.03*X*X*.1,.13)*(ax<4.3-.4*i)*(Y>10)*.7
        nl=line((ax-2.35-.42*(-3.9-Z))*.8,.17)*ss(-7.3,-6.3,Z)*ss(-3.6,-4.2,Z)*(Y>9); w=w+nl*1.0
        for q in (-.35,0,.35): w=w+line(Z-.1-(ax-4.9)*q*1.2,.09)*ss(4.6,5.0,ax)*ss(6.2,5.6,ax)*.8
        w=w+line(ax-.45-.05*(Z-2),.10)*ss(1.,1.5,Z)*ss(3,2.4,Z)*(Y>11)*.7+line(Z+1.35+.12*(ax-3.1)**2,.12)*(np.abs(ax-3.1)<1.5)*(Y>10)*.6; w=np.clip(w*(.5+1.0*fbm(T,1.4,2,5)),0,1)*o; col=col*(1-.20*w[:,None]); h=h-w*.0011; sp=ss(.70,.78,fbm(T,1.5,2,31))*o*.35*(1-dark); col=col*(1-sp[:,None]*np.array([.18,.30,.38]))
    if c.get('freckle'): fk=ss(.66,.74,fbm(T,3.8,2,14))*np.exp(-((Z+1.6)/2.6)**2)*(Y>8)*c['freckle']; col=col*(1-fk[:,None]*np.array([.12,.24,.30]))
    ao=x['ao'][:,None]; col=col*(1-(1-ao)*lerp(np.array([.52,.62,.65]),np.array([.55,.62,.64]),dark)); iq=(ss(.4,.9,x['inn']))[:,None]; col=lerp(col,np.array([.07,.03,.028]),iq); hr=x.get('_hair',0); wet=lip*.18+np.exp(-(((ax-2.0)/.25)**2+((Z+.05)/.2)**2))*.2; rough=lerp(.62-.08*g2(0,-2.5,1.6,2.6)-.05*fore-wet,.88,np.clip(hairy,0,1)); return col,rough,h
PAINT=dict(denim=p_denim,slacks=p_slacks,leg=p_knitleg,canvas=p_canvas,shell=p_shell,hoodie=p_fleece,puffer=p_puffer,wool=p_wool,cord=p_cord,knit=p_knit,cap=p_cap,boot=p_boot,sneaker=p_sneaker,pack=p_pack,frame=p_frame,eye=p_eye,hand=p_hand,glove=p_glove,curls=p_curls,head=p_head)
def strands(c,w,h): # hair texture cell: four different locks side by side, root at the top, plus alpha; second cell = curls
    R=np.random.default_rng(4); hc=np.array(c['hairc']); import cv2; S=4; rgb=np.zeros((h*S,w*S,3),np.float32)+hc*.45; al=np.zeros((h*S,w*S),np.float32); g=c.get('hair',{}).get('grey',0)
    for q in range(4):
        x0=q*w*S/4; W_=w*S/4
        for i in range(330):
            u=R.beta(1.6,1.6); x=x0+W_*(.06+.88*u); L=h*S*(R.uniform(.62,1.0) if R.random()<.7 else R.uniform(.3,.7))*(1-.35*abs(u-.5)); n=14; dx=R.normal()*W_*.05; ph=R.uniform(0,6.28); am=W_*.018*R.random(); y=np.linspace(-4,L,n); xs=np.clip(x+dx*(y/(h*S))**2+am*np.sin(y/(h*S)*7+ph),x0+3,x0+W_-3); P=np.stack([xs,y],1).astype(np.int32); b=R.uniform(.55,1.45); col=(hc*b if R.random()>g else np.array([.66,.64,.61])*R.uniform(.7,1.1)); th=int(R.choice([2,3,4])); cv2.polylines(rgb,[P],False,tuple(float(v) for v in col),th,cv2.LINE_AA); cv2.polylines(al,[P],False,1.,th+1,cv2.LINE_AA)
    rgb=cv2.resize(rgb,(w,h),interpolation=cv2.INTER_AREA); al=cv2.resize(al,(w,h),interpolation=cv2.INTER_AREA); return rgb,np.clip(al*1.25,0,1)
def curlcell(c,w,h):
    R=np.random.default_rng(9); hc=np.array(c['hairc']); import cv2; S=4; rgb=np.zeros((h*S,w*S,3),np.float32)+hc*.5; al=np.zeros((h*S,w*S),np.float32); y0=h*S/2
    for q in range(4):
        x0=q*w*S/4; W_=w*S/4
        for i in range(120):
            a=R.uniform(0,6.28); r=abs(R.normal())*.42; cx=x0+W_*(.5+.42*min(r,1)*math.cos(a)); cy=h*S*(.5+.42*min(r,1)*math.sin(a)); rr=int(R.uniform(.05,.11)*W_); s=R.uniform(0,360); cv2.ellipse(rgb,(int(cx),int(cy)),(rr,int(rr*R.uniform(.6,1))),R.uniform(0,180),s,s+R.uniform(170,330),tuple(float(v) for v in hc*R.uniform(.5,1.5)),3,cv2.LINE_AA); cv2.ellipse(al,(int(cx),int(cy)),(rr,rr),0,s,s+300,1.,4,cv2.LINE_AA)
        al[:,int(x0):int(x0)+4]=0; al[:,int(x0+W_)-4:int(x0+W_)]=0
    al[:4]=0; al[-4:]=0; return cv2.resize(rgb,(w,h),interpolation=cv2.INTER_AREA),np.clip(cv2.resize(al,(w,h),interpolation=cv2.INTER_AREA)*1.3,0,1)

# ---------- reduce, unwrap, bake ----------
def surfW(p,n,P): # weights at the nearest surface point that faces the same way, so a cuff never lends its weights to the hem beside it
    from mathutils import Vector
    T=tris(P.f); t=bvh(P.v,T); o=np.zeros((len(p),P.W.shape[1]),np.float32)
    for i in range(len(p)):
        h=t.find_nearest(Vector(p[i])); b=h[2]
        if h[1].dot(Vector(n[i]))<.2:
            c=[q for q in t.find_nearest_range(Vector(p[i]),.05) if q[1].dot(Vector(n[i]))>.3]
            if c: h=min(c,key=lambda q:q[3]); b=h[2]
        q=T[b]; d=1/(np.linalg.norm(P.v[q]-np.array(h[0]),axis=1)+1e-5); o[i]=(P.W[q]*(d/d.sum())[:,None]).sum(0)
    return o
def tris(f): return np.array([(q[0],q[i],q[i+1]) for q in f for i in range(1,len(q)-1)],int)
def low_mesh(P):
    import bmesh; bpy=bl(); T=tris(P.f); o=obj('lo',P.v,T.tolist(),attrs=dict(chart=P.charts if P.charts is not None else np.zeros(len(P.v)))); 
    if P.keepuv is not None: L=o.data.uv_layers.new(name='uv'); L.data.foreach_set('uv',P.keepuv.astype(np.float32).ravel())
    if len(T)>P.tris: modify(o,'DECIMATE',ratio=P.tris/len(T),use_collapse_triangulate=True)
    bm=bmesh.new(); bm.from_mesh(o.data)
    if P.extra.get('clip') is not None: z=P.extra['clip']; bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z>z],context='VERTS')
    bmesh.ops.triangulate(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free(); V,F=arr(o)
    if P.keepuv is None:
        ch=np.round(attr(o,'chart')) if P.charts is not None else np.zeros(len(V)); from scipy.spatial import cKDTree
        if P.charts is not None: cen=np.array([V[list(q)].mean(0) for q in F]); hc=P.v[T].mean(1); _,i=cKDTree(hc).query(cen); fc=np.array([np.bincount(np.asarray(P.charts)[T[j]].astype(int)).argmax() for j in i])
        else: fc=np.zeros(len(F),int)
        bm=bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        for e in bm.edges:
            if len(e.link_faces)==2: e.seam=bool(fc[e.link_faces[0].index]!=fc[e.link_faces[1].index])
        if P.name=='collar' or P.name=='strap' : # tubes: open them at the back
            for e in bm.edges:
                a,b=e.verts
                if a.co.y<0 and b.co.y<0 and (a.co.x>0)!=(b.co.x>0): pass
        bm.to_mesh(o.data); bm.free(); bpy.context.view_layer.objects.active=o
        for q in bpy.context.selected_objects: q.select_set(False)
        o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',margin=0,fill_holes=True) if P.charts is not None else bpy.ops.uv.smart_project(angle_limit=1.2,island_margin=0); bpy.ops.object.mode_set(mode='OBJECT')
    uv=np.empty(len(o.data.loops)*2,np.float32); o.data.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,3,2).astype(float); F=np.array(F)
    e1,e2=V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]; A3=np.linalg.norm(np.cross(e1,e2),axis=1).sum(); d1,d2=uv[:,1]-uv[:,0],uv[:,2]-uv[:,0]; A2=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]).sum(); return V,F,uv*math.sqrt(A3/max(A2,1e-12))*P.dens
def pack(UV,n_dummy): # all islands into the unit square
    bpy=bl(); n=len(UV); v=np.zeros((n*3,3)); v[:,:2]=UV.reshape(-1,2); key={};idx=[]
    # weld corners that share position in uv so that islands stay whole
    for p in np.round(v[:,:2],6): idx.append(key.setdefault(tuple(p),len(key)))
    pts=np.zeros((len(key),3)); 
    for k,i in key.items(): pts[i,:2]=k
    F=np.array(idx).reshape(-1,3); ok=[tuple(q) for q in F if len(set(q))==3]; o=obj('pack',pts,ok); L=o.data.uv_layers.new(name='uv'); L.data.foreach_set('uv',pts[np.array(ok).ravel(),:2].astype(np.float32).ravel()); bpy.context.view_layer.objects.active=o
    for q in bpy.context.selected_objects: q.select_set(False)
    o.select_set(True); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True,rotate_method='ANY',scale=True,margin_method='FRACTION',margin=.0045,shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    uv=np.empty(len(o.data.loops)*2,np.float32); o.data.uv_layers.active.data.foreach_get('uv',uv); uv=uv.reshape(-1,3,2); out=np.zeros((len(F),3,2)); m=np.zeros((len(key),2)); m[np.array(ok).ravel()]=uv.reshape(-1,2); g=np.array([len(set(q))==3 for q in F]); out[g]=uv
    for t in np.where(~g)[0]: out[t]=m[F[t][0]]   # slivers with no area
    return out
def ao_verts(parts,rays=28,dist=.16):
    from mathutils import Vector
    V=[];F=[];n=0
    for P in parts: V.append(P.v); F+=[tuple(a+n for a in q) for q in P.f]; n+=len(P.v)
    body=[P for P in parts if not P.name.startswith('hand')]; T0=bvh(np.vstack(V),F); V=[];F=[];n=0
    for P in body: V.append(P.v); F+=[tuple(a+n for a in q) for q in P.f]; n+=len(P.v)
    T1=bvh(np.vstack(V),F); R=np.random.default_rng(1); u=R.random((rays,2)) 
    for P in parts:
        T=T0 if P.name.startswith('hand') else T1   # hands swing, so they must not leave a shadow on the clothes
        N=normals(P.v,P.f); out=np.ones(len(P.v)); eps=.0015 if P.name in('head','eyeL','eyeR','glasses') else .004
        for i,(p,q) in enumerate(zip(P.v,N)):
            t=np.cross(q,[0,0,1] if abs(q[2])<.9 else [1,0,0]); t/=np.linalg.norm(t)+1e-9; b=np.cross(q,t); r=np.sqrt(u[:,0]); a=u[:,1]*6.283+i; D=(r*np.cos(a))[:,None]*t+(r*np.sin(a))[:,None]*b+np.sqrt(1-u[:,0])[:,None]*q; s=0; O=Vector(p+q*eps)
            for d in D:
                h=T.ray_cast(O,Vector(d),dist)
                if h[0] is not None: s+=1-h[3]/dist*.8
            out[i]=1-s/rays
        P.ao=np.clip(out*1.12,0,1)**1.15
def bake(c,parts,low,uvs,J,size):
    col=np.zeros((size,size,3),np.float32); nr=np.zeros((size,size,3),np.float32); nr[...,:2]=.5; nr[...,2]=.8; cov=np.zeros((size,size),bool); from mathutils import Vector
    for P,(V,F),UV in zip(parts,low,uvs):
        N=normals(V,F); px=UV*np.array([size,size]); T=tris(P.f); Nh=normals(P.v,P.f); bt=bvh(P.v,T); rows=[]
        for t in range(len(F)):
            a,b,c_=px[t]; x0,y0=np.floor(np.minimum(np.minimum(a,b),c_)-.5).astype(int); x1,y1=np.ceil(np.maximum(np.maximum(a,b),c_)+.5).astype(int); x0=max(x0,0);y0=max(y0,0);x1=min(x1,size-1);y1=min(y1,size-1)
            d=(b[0]-a[0])*(c_[1]-a[1])-(c_[0]-a[0])*(b[1]-a[1])
            if abs(d)<1e-9 or x1<x0 or y1<y0: continue
            X,Y=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5); X=X.ravel();Y=Y.ravel(); w1=((X-a[0])*(c_[1]-a[1])-(c_[0]-a[0])*(Y-a[1]))/d; w2=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/d; w0=1-w1-w2; m=(w0>-.12)&(w1>-.12)&(w2>-.12)&((w0>-.02)&(w1>-.02)&(w2>-.02)|True)
            if m.any(): rows.append(np.stack([X[m]-.5,Y[m]-.5,np.full(m.sum(),t),w0[m],w1[m],w2[m],np.minimum(np.minimum(w0,w1),w2)[m]],1))
        R=np.vstack(rows); R=R[np.argsort(R[:,6])]; xi,yi,t=R[:,0].astype(int),R[:,1].astype(int),R[:,2].astype(int); key=yi*size+xi; _,u=np.unique(key[::-1],return_index=True); u=len(key)-1-u; R=R[u];xi,yi,t=xi[u],yi[u],t[u]; w=R[:,3:6,None]
        p=(V[F[t]]*w).sum(1); n=(N[F[t]]*w).sum(1); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12
        hi=np.zeros(len(p),int); q=np.zeros_like(p)
        for i in range(len(p)):
            h=bt.find_nearest(Vector(p[i])); 
            if h[1].dot(Vector(n[i]))<.0: # wrong side of a thin sheet: look along the normal instead
                o_=Vector(p[i]); d=Vector(n[i]); g=bt.ray_cast(o_+d*.012,-d,.03); h=g if g[0] is not None and g[1].dot(d)>0 else h
            hi[i]=h[2]; q[i]=h[0]
        A,B,C_=(P.v[T[hi][:,k]] for k in range(3)); e0,e1,e2=B-A,C_-A,q-A; d00=(e0*e0).sum(1);d01=(e0*e1).sum(1);d11=(e1*e1).sum(1);d20=(e2*e0).sum(1);d21=(e2*e1).sum(1); de=d00*d11-d01*d01+1e-18; b1=np.clip((d11*d20-d01*d21)/de,0,1);b2=np.clip((d00*d21-d01*d20)/de,0,1); bw=np.stack([1-b1-b2,b1,b2],1)
        I=lambda a:(np.asarray(a,float)[T[hi]]*(bw[...,None] if np.ndim(a)==2 else bw)).sum(1); nh=I(Nh); nh/=np.linalg.norm(nh,axis=1,keepdims=True)+1e-12; fl=(nh*n).sum(1)<0; nh[fl]*=-1
        x=dict(p=q,r=I(P.r),n=nh,W=I(P.W),ao=I(P.ao),J=J,c=c); 
        for k_,a in P.extra.items(): x[k_]=I(a) if isinstance(a,np.ndarray) and len(a)==len(P.v) else a
        rgb,ro,h=P.paint(x)
        # detail height -> normal. gradients of u and v on the surface, in texture space
        E1,E2=V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]; du1,du2=UV[:,1]-UV[:,0],UV[:,2]-UV[:,0]; fn=np.cross(E1,E2); A2=(fn**2).sum(1)[:,None]+1e-20; g1=np.cross(E2,fn)/A2; g2=np.cross(fn,E1)/A2; gu=g1*du1[:,0:1]+g2*du2[:,0:1]; gv=g1*du1[:,1:2]+g2*du2[:,1:2]
        H=np.full((size,size),np.nan); H[yi,xi]=h; def_=lambda a,b:np.where(np.isnan(a-b),0,a-b); Hx=.5*(def_(np.roll(H,-1,1),H)+def_(H,np.roll(H,1,1))); Hy=.5*(def_(np.roll(H,-1,0),H)+def_(H,np.roll(H,1,0))); hu=Hx[yi,xi]*size; hv=Hy[yi,xi]*size
        gu_,gv_=gu[t],gv[t]; gr=gu_*hu[:,None]+gv_*hv[:,None]; L=np.linalg.norm(gr,axis=1,keepdims=True); gr*=np.minimum(1,1.2/np.maximum(L,1e-9)); nn=nh-gr; nn/=np.linalg.norm(nn,axis=1,keepdims=True)
        pu=gu_-n*(gu_*n).sum(1,keepdims=True); pv=gv_-n*(gv_*n).sum(1,keepdims=True); s_=1/np.sqrt(np.maximum((pu**2).sum(1),(pv**2).sum(1))+1e-20); pu*=s_[:,None];pv*=s_[:,None]
        auu,avv,auv=(pu*pu).sum(1),(pv*pv).sum(1),(pu*pv).sum(1); bu,bv=(nn*pu).sum(1),(nn*pv).sum(1); D=auu*avv-auv**2+1e-12; tx=(bu*avv-bv*auv)/D; ty=(bv*auu-bu*auv)/D; tz=np.maximum((nn*n).sum(1),.05); l=np.sqrt(tx*tx+ty*ty+tz*tz)
        col[yi,xi]=np.clip(rgb,0,1); nr[yi,xi]=np.stack([tx/l*.5+.5,ty/l*.5+.5,np.clip(ro,0,1)],1); cov[yi,xi]=True
    return col,nr,cov
def cached(name,part,key,fn): # returns (Part, object)
    import hashlib,pickle; h=hashlib.md5(json.dumps([SIMV,key],sort_keys=True).encode()).hexdigest()[:10]; f=f'{WORK}/sim_{name}_{part}_{h}.pkl'
    if os.path.exists(f):
        d=pickle.load(open(f,'rb')); d['paint']=PAINT[d['extra']['k']['kind']]; P=Part.__new__(Part); P.__dict__.update(d); return P,obj(part,P.v,P.f)
    P,o=fn(); d=dict(P.__dict__); d['paint']=None; pickle.dump(d,open(f,'wb')); return P,o
SIMV=5
def build(name):
    import time; t0=time.time(); from cast import CAST; from PIL import Image; from scipy.ndimage import distance_transform_edt; c=CAST[name]; reset(); v=morph(c); J=joints(v); v,J=relaxed(v,J); v,J=stance(v,J); W=weights(); log=lambda m:print(f'{name} {m} {time.time()-t0:.0f}s',flush=True)
    ok=np.array([all(W[a].sum()>0 for a,b in q) for q in base()[2]['body']]); B=obj('B',v[:13380],[[a for a,b in q] for q in base()[2]['body']]); parts=[]
    lg=[[a for a,b in q] for q in base()[2]['body'] if min(v[a][2] for a,b in q)>.16]; Bl=obj('Bl',v[:13380],lg)
    bk={k:c[k] for k in('gender','age','muscle','weight','race','height','shoes')}; bk['t']={k:w for k,w in c.get('targets',{}).items() if k.split('/')[0] not in('nose','chin','cheek','eyes','mouth','head','ears','forehead','eyebrows')}
    sh=shoes(c,J,v,W); so=[obj('sh',q.v,q.f) for q in sh]; Pp,po=cached(name,'pants',[bk,c['pants']],lambda:pants(c,[Bl],J,v,W)); log('pants'); Pt,to=cached(name,'top',[bk,c['pants'],c['top']],lambda:top(c,[B,po],J,v,W)); log('top'); Pp.extra['clip']=J['hips'][2]+max(c['top'].get('hem',-.07)+.10,-.36); parts+=[Pp,Pt]
    parts+=sh; ho=head_part(c,v,J,W); hv,hf=arr(ho); nb=bvh(hv,hf)
    for q in ('collar2','collar'):
        if c.get(q): parts.append(collar({**c,'collar':c[q]},Pt,J,nb))
    C=headcentre(J); sk=[q for q in hf if hv[list(q),2].min()>C[2]-.14]; hull=hull_fn(hv,sk,C); luv=np.empty(len(ho.data.loops)*2,np.float32); 
    modify(ho,'SUBSURF',levels=1,render_levels=1); V,F=arr(ho); T0=[]; ul=np.empty(len(ho.data.loops)*2,np.float32); ho.data.uv_layers.active.data.foreach_get('uv',ul); ul=ul.reshape(-1,2); keep=[]; st=0
    for q in F:
        for i in range(1,len(q)-1): keep+=[ul[st],ul[st+i],ul[st+i+1]]
        st+=len(q)
    parts.append(Part('head',V,F,getW(ho),0,PAINT['head'],c.get('headtris',3300),keepuv=np.array(keep),dens=c.get('headdens',2.1),lod=.13,extra=dict(inn=attr(ho,'inn'),tm=np.stack([attr(ho,k) for k in('tx','ty','tz')],1))))
    parts+=[mouth_lining(v,J,W)]+eyes(v,J,W)+hands(c,v,J,W)+headgear(c,J,hull)+backpack(c,Pt,J)+glasses(c,J,hv,hf); st,ex=hair(c,J,hull,hv,hf,parts); parts+=ex; log('parts '+' '.join(f'{p.name}:{len(p.v)}' for p in parts)); ao_verts(parts); log('ao')
    low=[];uv=[]
    for P in parts: V,F,U=low_mesh(P); low.append((V,F)); off=len(uv)*3.; uv.append(U+[off,0])
    cell=[];HW=c.get('cell',(.34,.44))
    if st: a,b=HW; cell=[np.array([[[0,-5],[a,-5],[a,-5+b]],[[0,-5],[a,-5+b],[0,-5+b]]],float),np.array([[[3,-5],[3+a,-5],[3+a,-5+a*.25]],[[3,-5],[3+a,-5+a*.25],[3,-5+a*.25]]],float)]
    U=pack(np.concatenate(uv+cell),0); n=0; uvs=[]
    for q in uv+cell: uvs.append(U[n:n+len(q)]); n+=len(q)
    cells=uvs[len(uv):]; uvs=uvs[:len(uv)]; log('atlas tris %d'%sum(len(f) for _,f in low)); size=c.get('size',1024); col,nr,cov=bake(c,parts,low,uvs,J,size); log('bake'); al=np.ones((size,size),np.float32)
    G=[] # hair strips: map into their cells
    import cv2
    for k,q in enumerate(cells):
        w,h=int(np.linalg.norm(q[0,1]-q[0,0])*size)+1,int(np.linalg.norm(q[0,2]-q[0,1])*size)+1; rgb,a=strands(c,w,h) if k==0 else curlcell(c,w,h); src=np.float32([[0,0],[w,0],[w,h]]); M_=cv2.getAffineTransform(src,np.float32(q[0]*size)); m=cv2.warpAffine(np.ones((h,w),np.float32),M_,(size,size))>.5; R_=cv2.warpAffine(rgb,M_,(size,size),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE); A_=cv2.warpAffine(a,M_,(size,size)); col[m]=R_[m]; al[m]=A_[m]; nr[m]=[.5,.5,.62]; cov|=m
        G.append((q[0,0],q[0,1]-q[0,0],q[0,2]-q[0,1]))
    ix=distance_transform_edt(~cov,return_distances=False,return_indices=True); col=col[ix[0],ix[1]]; nr=nr[ix[0],ix[1]]; Image.fromarray((np.dstack([col,al])*255+.5).astype(np.uint8)).save(f'{WORK}/{name}_c.png'); Image.fromarray((np.clip(nr,0,1)*255+.5).astype(np.uint8)).save(f'{WORK}/{name}_n.png')
    # final arrays, full and far version
    from scipy.spatial import cKDTree; out={}
    for L in (0,1):
        VV=[];NN=[];UU=[];WW=[];RR=[];FF=[];n=0
        for P,(V,F),U in zip(parts,low,uvs):
            if L:
                if not P.lod: continue
                o=obj('l',V,F.tolist()); q=o.data.uv_layers.new(name='uv'); q.data.foreach_set('uv',U.astype(np.float32).ravel()); modify(o,'DECIMATE',ratio=max(P.lod,8/len(F)),use_collapse_triangulate=True); V,F=arr(o); F=tris(F); u=np.empty(len(o.data.loops)*2,np.float32); o.data.uv_layers.active.data.foreach_get('uv',u); U=u.reshape(-1,3,2)
            N=normals(V,F); w=surfW(V,N,P); key={};f=[]
            for t in range(len(F)):
                r=[]
                for k in range(3):
                    kk=(int(F[t][k]),round(float(U[t][k][0]),5),round(float(U[t][k][1]),5)); i=key.get(kk)
                    if i is None: i=key[kk]=n+len(key); VV.append(V[kk[0]]);NN.append(N[kk[0]]);UU.append(U[t][k]);WW.append(w[kk[0]]);RR.append(P.region)
                    r.append(i)
                f.append(r)
            FF+=f; n+=len(key)
        if st:
            q=st; base_=n; uu=q['uv']; P0=np.array([G[int(k)][0]+G[int(k)][1]*a+G[int(k)][2]*b for a,b,k in uu]); nn=q['v']-C; nn[:,2]=np.maximum(nn[:,2],-.05)*.8; nn/=np.linalg.norm(nn,axis=1,keepdims=True); VV+=list(q['v']);NN+=list(nn);UU+=list(P0);WW+=list(q['W']);RR+=[5]*len(nn); FF+=[[base_+x for x in t] for t in tris(q['lod'] if L else q['f'])]
        out.update({f'v{L}':np.array(VV,np.float32),f'n{L}':np.array(NN,np.float32),f'u{L}':np.array(UU,np.float32),f'w{L}':np.array(WW,np.float32),f'r{L}':np.array(RR,np.uint8),f'f{L}':np.array(FF,np.int32)}); print(name,'lod',L,'tris',len(FF),'verts',len(VV))
    out['j']=np.array([J[b] for b in BONES],np.float32); out['h']=c['height']; np.savez(f'{WORK}/{name}.npz',**out); log('done')
def write_glb():
    from PIL import Image; from cast import CAST; import struct; os.makedirs(ROOT+'/assets/people',exist_ok=True); bin_=bytearray(); bv=[];ac=[];me=[];no=[];ex={}
    def add(a,typ,ct,norm=False,mm=None,tgt=34962):
        while len(bin_)%4: bin_.append(0)
        o=len(bin_); b=a.tobytes(); bin_.extend(b); v=dict(buffer=0,byteOffset=o,byteLength=len(b),target=tgt); st=a.nbytes//len(a) if tgt==34962 else 0
        if st: v['byteStride']=st
        bv.append(v); q=dict(bufferView=len(bv)-1,componentType=ct,count=len(a),type=typ)
        if norm: q['normalized']=True
        if mm: q['min'],q['max']=mm
        ac.append(q); return len(ac)-1
    for n in CAST:
        f=f'{WORK}/{n}.npz'
        if not os.path.exists(f): continue
        d=np.load(f); B=lambda a:np.stack([a[:,0],a[:,2],-a[:,1]],1)
        for L in (0,1):
            v,nn=B(d[f'v{L}']),B(d[f'n{L}']); s=float(np.abs(v-[0,1,0]).max()); q=np.zeros((len(v),4),np.int16); q[:,:3]=np.round((v-[0,1,0])/s*32767); N=np.zeros((len(v),4),np.int8); N[:,:3]=np.round(nn/np.maximum(np.linalg.norm(nn,axis=1,keepdims=True),1e-9)*127); U=np.round(np.clip(d[f'u{L}'],0,1)*65535).astype(np.uint16)
            w=d[f'w{L}']; i=np.argsort(-w,1)[:,:4]; ww=np.take_along_axis(w,i,1); ww/=ww.sum(1,keepdims=True); k=np.round(ww*255).astype(int); k[:,0]+=255-k.sum(1); i=np.where(k==0,0,i); R=np.zeros((len(v),4),np.uint8); R[:,0]=d[f'r{L}']; F=d[f'f{L}'].astype(np.uint16).ravel()
            at=dict(POSITION=add(q,'VEC3',5122,True,([int(x) for x in q[:,:3].min(0)],[int(x) for x in q[:,:3].max(0)])),NORMAL=add(N,'VEC3',5120,True),TEXCOORD_0=add(U,'VEC2',5123,True),JOINTS_0=add(i.astype(np.uint8),'VEC4',5121),WEIGHTS_0=add(k.astype(np.uint8),'VEC4',5121,True),COLOR_0=add(R,'VEC4',5121,True))
            me.append(dict(name=f'{n}_{L}',primitives=[dict(attributes=at,indices=add(F,'SCALAR',5123,tgt=34963))])); no.append(dict(name=f'{n}_{L}',mesh=len(me)-1,translation=[0,1,0],scale=[s]*3))
        ex[n]=dict(h=float(d['h']),j=[round(float(x),4) for x in B(d['j']).ravel()])
        z=CAST[n].get('out',1024); c=Image.open(f'{WORK}/{n}_c.png'); m=Image.open(f'{WORK}/{n}_n.png'); hasA=np.asarray(c)[...,3].min()<250
        if c.size[0]!=z: c=c.resize((z,z),Image.LANCZOS); m=m.resize((z,z),Image.LANCZOS)
        (c if hasA else c.convert('RGB')).save(f'{ROOT}/assets/people/{n}_c.webp',quality=CAST[n].get('q',80),method=6,alpha_quality=60,use_sharp_yuv=True); m.save(f'{ROOT}/assets/people/{n}_n.webp',quality=CAST[n].get('qn',78),method=6,use_sharp_yuv=True)
    while len(bin_)%4: bin_.append(0)
    js=dict(asset=dict(version='2.0',generator='tools/people.py'),extensionsUsed=['KHR_mesh_quantization'],extensionsRequired=['KHR_mesh_quantization'],scene=0,scenes=[dict(nodes=list(range(len(no))))],nodes=no,meshes=me,accessors=ac,bufferViews=bv,buffers=[dict(byteLength=len(bin_))],extras=dict(bones=BONES,parent=[-1 if PARENT[b] is None else BI[PARENT[b]] for b in BONES],people=ex)); j=json.dumps(js,separators=(',',':')).encode(); j+=b' '*(-len(j)%4)
    open(ROOT+'/assets/people.glb','wb').write(struct.pack('<4sII',b'glTF',2,28+len(j)+len(bin_))+struct.pack('<I4s',len(j),b'JSON')+j+struct.pack('<I4s',len(bin_),b'BIN\0')+bytes(bin_)); import glob; print('people.glb',os.path.getsize(ROOT+'/assets/people.glb')//1024,'KB; textures',sum(os.path.getsize(f) for f in glob.glob(ROOT+'/assets/people/*'))//1024,'KB',list(ex))
if __name__=='__main__':
    sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
    if sys.argv[1]=='build':
        for n in sys.argv[2].split(','): build(n)
    elif sys.argv[1]=='pack': write_glb()
