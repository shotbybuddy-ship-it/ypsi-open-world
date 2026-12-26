# Small geometry builder on top of Blender (bpy). x = east, y = north, z = up, metres.
import bpy, numpy as np, math
TILE=dict(brick=2,brickpaint=2,stone=2.4,asphalt=5,concrete=3,paver=1.6,shingle=2,siding=1,wood=1.2,bark=1.2,gravel=2.5,grass=4)
class G:
    def __init__(s): s.m={}; s.T=[np.eye(4)]
    def _b(s,mat): return s.m.setdefault(mat,dict(v=[],f=[],uv=[],c=[],s=[]))
    def push(s,x=0,y=0,z=0,rot=0,sc=(1,1,1)):
        c,n=math.cos(rot),math.sin(rot); M=np.array([[c*sc[0],-n*sc[1],0,x],[n*sc[0],c*sc[1],0,y],[0,0,sc[2],z],[0,0,0,1]],float); s.T.append(s.T[-1]@M); return s
    def pushm(s,M): s.T.append(s.T[-1]@M); return s
    def pop(s): s.T.pop()
    def _tx(s,p): p=np.asarray(p,float); M=s.T[-1]; return p@M[:3,:3].T+M[:3,3]
    def poly(s,mat,pts,col=(1,1,1),uv=None):
        p=np.asarray(pts,float); b=s._b(mat)
        if uv is None:
            n=np.zeros(3)
            for i in range(len(p)): n+=np.cross(p[i],p[(i+1)%len(p)])
            n/=np.linalg.norm(n)+1e-12
            u=np.array([1.,0,0]) if abs(n[2])>.999 else np.cross([0,0,1.],n); u/=np.linalg.norm(u); v=np.cross(n,u); t=TILE.get(mat.split('.')[0],1)
            uv=np.c_[p@u/t,p@v/t]
        k=len(b['v']); b['v']+=s._tx(p).tolist(); b['f'].append(list(range(k,k+len(p)))); b['uv']+=[tuple(q) for q in uv]; b['c']+=[tuple(col)]*len(p); b['s'].append(False)
    def box(s,mat,x0,y0,z0,x1,y1,z1,col=(1,1,1),skip=''):
        P=lambda *a:a
        F={'f':[(x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1)],'b':[(x1,y1,z0),(x0,y1,z0),(x0,y1,z1),(x1,y1,z1)],'l':[(x0,y1,z0),(x0,y0,z0),(x0,y0,z1),(x0,y1,z1)],'r':[(x1,y0,z0),(x1,y1,z0),(x1,y1,z1),(x1,y0,z1)],'t':[(x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)],'d':[(x0,y1,z0),(x1,y1,z0),(x1,y0,z0),(x0,y0,z0)]}
        for k,q in F.items():
            if k not in skip: s.poly(mat,q,col)
    def cbox(s,mat,cx,cy,z0,w,d,h,col=(1,1,1),skip=''): s.box(mat,cx-w/2,cy-d/2,z0,cx+w/2,cy+d/2,z0+h,col,skip)
    def grid(s,mat,P,col=(1,1,1),cu=False,cv=False,uvs=None,smooth=True,flip=False):
        P=np.asarray(P,float); n,m,_=P.shape; b=s._b(mat); t=TILE.get(mat.split('.')[0],1)
        if cu: P=np.concatenate([P,P[:1]],0); n+=1
        if cv: P=np.concatenate([P,P[:,:1]],1); m+=1
        if uvs is None:
            U=np.zeros((n,m)); V=np.zeros((n,m)); U[:,1:]=np.cumsum(np.linalg.norm(np.diff(P,axis=1),axis=2),1); V[1:]=np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=2),0); U=U[:1].repeat(n,0) if n else U; uvs=np.dstack([U/t,V/t])
        k=len(b['v']); b['v']+=s._tx(P.reshape(-1,3)).tolist(); b['uv']+=[tuple(q) for q in np.asarray(uvs).reshape(-1,2)]
        c=np.asarray(col,float); b['c']+=[tuple(col)]*(n*m) if c.ndim==1 else [tuple(q) for q in c.reshape(-1,3)]
        for i in range(n-1):
            for j in range(m-1):
                a,bb,cc,d=k+i*m+j,k+i*m+j+1,k+(i+1)*m+j+1,k+(i+1)*m+j
                b['f'].append([a,d,cc,bb] if flip else [a,bb,cc,d]); b['s'].append(smooth)
    def lathe(s,mat,prof,seg=16,col=(1,1,1),smooth=True,cx=0,cy=0):
        P=[[(cx+r*math.cos(a),cy+r*math.sin(a),z) for a in [2*math.pi*j/seg for j in range(seg)]] for r,z in prof]; s.grid(mat,P,col,cv=True,smooth=smooth)
    def cyl(s,mat,cx,cy,z0,r,h,seg=12,col=(1,1,1),r2=None,cap=True,smooth=True):
        r2=r if r2 is None else r2; s.lathe(mat,[(r,z0),(r2,z0+h)],seg,col,smooth,cx,cy)
        if cap: s.poly(mat,[(cx+r2*math.cos(2*math.pi*j/seg),cy+r2*math.sin(2*math.pi*j/seg),z0+h) for j in range(seg)],col)
    def tube(s,mat,path,rad,seg=6,col=(1,1,1),cap=False):
        path=np.asarray(path,float); n=len(path); rad=np.broadcast_to(rad,(n,)); T=np.gradient(path,axis=0); T/=np.linalg.norm(T,axis=1)[:,None]+1e-9
        ref=np.array([0,0,1.]) if abs(T[0][2])<.9 else np.array([1.,0,0]); R=[]
        for i in range(n):
            u=np.cross(ref,T[i]); u/=np.linalg.norm(u)+1e-9; v=np.cross(T[i],u); ref=v if abs(T[0][2])<.9 or True else ref
            u=np.cross(v,T[i]); R.append([path[i]+rad[i]*(math.cos(a)*u+math.sin(a)*v) for a in [2*math.pi*j/seg for j in range(seg)]])
        s.grid(mat,R,col,cv=True,flip=True)
        if cap: s.poly(mat,R[-1][::-1],col)
    def text(s,mat,body,x,y,z,size,col=(1,1,1),font=None,depth=.02,maxw=None):
        c=bpy.data.curves.new('t','FONT'); c.body=body; c.size=size; c.align_x='CENTER'; c.align_y='CENTER'; c.extrude=depth; c.resolution_u=2
        if font: c.font=font
        o=bpy.data.objects.new('t',c); bpy.context.collection.objects.link(o); bpy.context.view_layer.update(); me=o.to_mesh(); w=max(v.co.x for v in me.vertices)-min(v.co.x for v in me.vertices); k=min(1,(maxw or 1e9)/w)
        for p in me.polygons: s.poly(mat,[(x+me.vertices[i].co.x*k,y-me.vertices[i].co.z,z+me.vertices[i].co.y*k) for i in p.vertices],col)
        o.to_mesh_clear(); bpy.data.objects.remove(o)
    def objects(s,name):
        for mat,b in s.m.items():
            me=bpy.data.meshes.new(f'{name}|{mat}'); me.from_pydata(b['v'],[],b['f']); L=me.loops; vi=np.empty(len(L),int); L.foreach_get('vertex_index',vi)
            uv=me.uv_layers.new(name='UVMap'); uv.data.foreach_set('uv',np.asarray(b['uv'],np.float32)[vi].ravel())
            ca=me.color_attributes.new('Color','FLOAT_COLOR','POINT'); C=np.ones((len(b['v']),4),np.float32); C[:,:3]=np.asarray(b['c'],np.float32); ca.data.foreach_set('color',C.ravel()); me.color_attributes.active_color=ca
            me.polygons.foreach_set('use_smooth',np.asarray(b['s'],bool)); M=bpy.data.materials.get(mat) or bpy.data.materials.new(mat); me.materials.append(M); me.validate()
            o=bpy.data.objects.new(f'{name}|{mat}',me); bpy.context.collection.objects.link(o)
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def export(path):
    bpy.ops.export_scene.gltf(filepath=path,export_format='GLB',export_yup=True,export_vertex_color='ACTIVE',export_all_vertex_colors=False,export_materials='EXPORT',export_animations=False,export_apply=False)
def lin(h):
    h=h.lstrip('#'); return tuple(((int(h[i:i+2],16)/255)**2.2) for i in (0,2,4))
