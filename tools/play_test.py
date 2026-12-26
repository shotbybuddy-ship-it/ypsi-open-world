# Plays the whole world without drawing: walks real sidewalks, bumps walls, visits every marker and lantern, checks errors and speed.
import json,threading,http.server,functools,fcntl,os,sys
from playwright.sync_api import sync_playwright
lock=open('/tmp/ypsi_render.lock','w'); fcntl.flock(lock,fcntl.LOCK_EX); ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
class Q(http.server.SimpleHTTPRequestHandler):
    def log_message(s,*a): pass
srv=http.server.ThreadingHTTPServer(('127.0.0.1',0),functools.partial(Q,directory=ROOT)); threading.Thread(target=srv.serve_forever,daemon=True).start()
JS=r"""()=>{const y=__ypsi,p=y.pl,c=y.ctx,W=y.W,D=W.D,out=[],S=1/30;let t=100;c.playing=true;const R=W.rng(4);
 const step=n=>{for(let i=0;i<n;i++)y.frame(S,t+=S)};const press=(k,v)=>v?c.keys.add(k):c.keys.delete(k);
 const walk=(tx,tz,max,near=1.2)=>{press('KeyW',1);let n=0,stuck=0,lx=p.x,lz=p.z;while(Math.hypot(tx-p.x,tz-p.z)>near&&n<max*30){p.yaw=Math.atan2(-(tx-p.x),-(tz-p.z));y.frame(S,t+=S);if(++n%30==0){if(Math.hypot(p.x-lx,p.z-lz)<.25)stuck++;lx=p.x;lz=p.z;if(stuck>3)break}}press('KeyW',0);return Math.hypot(tx-p.x,tz-p.z)};
 // sidewalks: 60 random stretches must be walkable end to end
 const ws=D.walks.filter(w=>w.t=='sidewalk'&&Math.hypot(w.p[0][0]-w.p.at(-1)[0],w.p[0][1]-w.p.at(-1)[1])>25);let bad=[];for(let i=0;i<60;i++){const w=ws[Math.floor(R()*ws.length)],a=w.p[0],b=w.p.at(-1);if([a,b].some(q=>q[0]<W.BOUNDS.x0+35||q[0]>W.BOUNDS.x1-35||q[1]<W.BOUNDS.z0+35||q[1]>W.BOUNDS.z1-35))continue;y.go(...a);p.view=1;let ok=true;for(const q of w.p.slice(1)){const d=walk(...q,Math.hypot(q[0]-p.x,q[1]-p.z)/1.6+8,1.6);if(d>1.8){bad.push({from:a,stuck:[+p.x.toFixed(1),+p.z.toFixed(1)],goal:q});ok=false;break}}}out.push(['sidewalks blocked',bad.length,bad.slice(0,12)]);
 // markers and lanterns
 for(const [k,L] of [['marker',W.STORIES],['lantern',W.LANTERNS]]){const miss=[];for(const o of L){let ok=false;for(let a=0;a<8&&!ok;a++){const x=o.at[0]+5*Math.cos(a*.785),z=o.at[1]+5*Math.sin(a*.785);if([3,6].includes(W.ground(x,z)))continue;y.go(x,z);ok=walk(...o.at,7,k=='marker'?2.6:1.3)<(k=='marker'?2.8:1.5)}if(!ok)miss.push([o.t,o.at])}out.push([k+'s unreachable',miss.length,miss])}
 // walls: run at 60 buildings, must never end up inside
 let inside=0,wh=[];for(let i=0;i<60;i++){const b=D.buildings[Math.floor(R()*D.buildings.length)];if(b.c[0]<W.BOUNDS.x0+60||b.c[0]>W.BOUNDS.x1-60||b.c[1]<W.BOUNDS.z0+60||b.c[1]>W.BOUNDS.z1-60)continue;const a=R()*6.28,x=b.c[0]+Math.cos(a)*(b.box[2]-b.box[0]+6),z=b.c[1]+Math.sin(a)*(b.box[3]-b.box[1]+6);y.go(x,z);press('ShiftLeft',1);walk(...b.c,5,.5);press('ShiftLeft',0);if(W.buildingsNear(p.x,p.z).some(q=>W.inPoly(p.x,p.z,q.p))){inside++;wh.push([b.a,+p.x.toFixed(1),+p.z.toFixed(1)])}}out.push(['walked into a building',inside,wh.slice(0,8)]);
 // surfaces: feet height must agree with the ground everywhere on foot
 let nan=0;for(let i=0;i<4000;i++){const x=W.BOUNDS.x0+R()*(W.BOUNDS.x1-W.BOUNDS.x0),z=W.BOUNDS.z0+R()*(W.BOUNDS.z1-W.BOUNDS.z0);if(!isFinite(W.floorAt(x,z)))nan++}out.push(['bad heights',nan]);
 // bridges and long routes
 for(const d of W.DECKS){if(d.k=='rail')continue;const L=Math.hypot(d.b[0]-d.a[0],d.b[1]-d.a[1]),ux=(d.b[0]-d.a[0])/L,uz=(d.b[1]-d.a[1])/L;for(const side of d.k=='foot'?[0]:[-1,1]){const o=side*(d.w/2-1.3),A=[d.a[0]-ux*(d.k=='foot'?-1:9)-uz*o,d.a[1]-uz*(d.k=='foot'?-1:9)+ux*o],B=[d.b[0]+ux*(d.k=='foot'?-1:9)-uz*o,d.b[1]+uz*(d.k=='foot'?-1:9)+ux*o];Object.assign(p,{x:A[0],z:A[1],y:d.k=='foot'?W.floorAt(...A,d.ya+.3):W.floorAt(...A),speed:0,air:false});const q=walk(...B,L/1.6+20,2.5);out.push(['bridge '+(d.n??d.k)+' side '+side,q<3?'ok':'STUCK at '+[p.x,p.z,p.y].map(v=>+v.toFixed(1))+' going to '+B.map(v=>+v.toFixed(1))])}}
 // cost of one frame of game logic, and settings sweep
 y.go(42,4);step(30);const t0=performance.now();step(200);out.push(['logic ms per frame',+((performance.now()-t0)/200).toFixed(2)]);for(const s of ['spring','summer','fall','winter'])for(const w of Object.keys(y.UI.WX))for(const h of [3,8,13,19.5]){y.atmo.set({season:s,hour:h,...y.UI.WX[w]});step(2)}out.push(['settings sweep','ok']);
 const V=c.mods.vehicles;out.push(['modules',Object.keys(c.mods).join(' '),'vehicle spots',V?.spots?.length??0]);return out}"""
with sync_playwright() as p:
    b=p.chromium.launch(args=['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']); pg=b.new_page(viewport=dict(width=640,height=360)); errs=[]
    pg.on('pageerror',lambda e:errs.append('PAGE '+str(e)[:700])); pg.on('console',lambda m:errs.append(m.text[:900]) if m.type=='error' else None); pg.set_default_timeout(900000)
    pg.add_init_script('window.__manual=1;window.__only=%s'%json.dumps(os.environ.get('ONLY'))); pg.goto(f'http://127.0.0.1:{srv.server_port}/index.html'); pg.wait_for_function('window.__ypsi',timeout=300000)
    for r in pg.evaluate(JS): print(*r)
    print('ERRORS',len(set(errs))); print('\n'.join(dict.fromkeys(errs))); b.close()
