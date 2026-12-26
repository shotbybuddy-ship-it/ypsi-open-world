# Render chosen views headless. Usage: python3 tools/shot.py views.json out_prefix [WxH]   (waits its turn: one render job at a time)
# view: {"name","x","z","yaw","pitch","view":1|3,"q":0-2,"cam":[x,y,z] free camera,"fov","n":frames,"set":{atmosphere},"wx":"rain","js":"code using y (window.__ypsi), c (ctx), p (player)"}
# optional env ONLY=ground,buildings loads just those modules (faster)
import sys,json,threading,http.server,functools,time,os,fcntl,base64
from playwright.sync_api import sync_playwright
lock=open('/tmp/ypsi_render.lock','w'); fcntl.flock(lock,fcntl.LOCK_EX)
views=json.load(open(sys.argv[1])); pre=sys.argv[2]; W,H=(int(a) for a in (sys.argv[3] if len(sys.argv)>3 else '1100x620').split('x')); ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
class Q(http.server.SimpleHTTPRequestHandler):
    def log_message(s,*a): pass
srv=http.server.ThreadingHTTPServer(('127.0.0.1',0),functools.partial(Q,directory=ROOT)); threading.Thread(target=srv.serve_forever,daemon=True).start()
with sync_playwright() as p:
    b=p.chromium.launch(args=['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']); pg=b.new_page(viewport=dict(width=W,height=H)); errs=[]
    pg.on('console',lambda m:errs.append(m.text[:1500]) if m.type in('error','warning') and 'GPU stall' not in m.text else None); pg.on('pageerror',lambda e:errs.append('PAGEERR '+str(e)[:900]))
    pg.add_init_script('window.__manual=1;window.__only=%s'%json.dumps(os.environ.get('ONLY'))); t=time.time(); pg.goto(f'http://127.0.0.1:{srv.server_port}/index.html')
    try: pg.wait_for_function('window.__ypsi',timeout=240000)
    except Exception: print('LOAD FAIL',pg.inner_text('body')[:300]); print('\n'.join(errs[:8])); sys.exit(1)
    print('loaded',round(time.time()-t,1),'s')
    for v in views:
        t=time.time(); r=pg.evaluate("""async v=>{const y=window.__ypsi,p=y.pl,c=y.ctx;y.setQ(v.q??2);y.cam.fov=v.fov??66;y.cam.updateProjectionMatrix();if(v.wx)y.atmo.set(y.UI.WX[v.wx]);if(v.set)y.atmo.set(v.set);Object.assign(p,{drone:false,view:v.view??1,x:v.x??0,z:v.z??0,yaw:v.yaw??0,face:v.face??v.yaw??0,pitch:v.pitch??0,speed:0,air:false});p.y=v.py??y.W.floorAt(p.x,p.z)+.02;if(v.cam){p.x=v.cam[0];p.z=v.cam[2];p.y=y.W.floorAt(p.x,p.z)}if(v.js)await (0,eval)('(async(y,c,p)=>{'+v.js+'})')(y,c,p);for(let i=0;i<(v.n??11);i++)y.frame(.033,(v.t??10)+i*.033);if(v.cam){y.cam.position.set(...v.cam);y.cam.rotation.set(v.pitch??0,v.yaw??0,0,'YXZ');c.me&&(c.me.root.visible=false);y.atmo.update(y.cam,y.cam.position.clone().setY(y.W.height(v.cam[0],v.cam[2])))}y.renderer.info.autoReset=false;y.renderer.info.reset();y.draw();const i=y.renderer.info.render;return[i.calls,i.triangles,document.getElementById('v').toDataURL('image/jpeg',.92),y.renderer.info.memory.geometries]}""",v)
        open(f"{pre}{v['name']}.jpg",'wb').write(base64.b64decode(r[2].split(',')[1])); print(v['name'],'calls',r[0],'tris',r[1],'geoms',r[3],round(time.time()-t,1),'s')
    print('\n'.join(dict.fromkeys(errs)) or 'no errors'); b.close()
