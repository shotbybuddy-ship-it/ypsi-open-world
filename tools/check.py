# Plays the world without drawing: walks to every marker and lantern, bumps walls, checks the train and gates.
import json,threading,http.server,functools
from playwright.sync_api import sync_playwright
class Q(http.server.SimpleHTTPRequestHandler):
    def log_message(s,*a): pass
srv=http.server.ThreadingHTTPServer(('127.0.0.1',0),functools.partial(Q,directory='/home/claude/ypsi')); threading.Thread(target=srv.serve_forever,daemon=True).start()
with sync_playwright() as p:
    b=p.chromium.launch(args=['--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']); pg=b.new_page(viewport=dict(width=1280,height=760)); errs=[]
    pg.on('pageerror',lambda e:errs.append(str(e)[:500])); pg.on('console',lambda m:errs.append(m.text[:300]) if m.type=='error' else None); pg.add_init_script('window.__manual=1'); pg.goto(f'http://127.0.0.1:{srv.server_port}/index.html'); pg.wait_for_function('window.__ypsi',timeout=150000)
    pg.evaluate("__ypsi.setQ(2);for(let i=0;i<14;i++)__ypsi.frame(.03,i*.03);__ypsi.titleCam(.01);__ypsi.draw()"); pg.screenshot(path='shots/ui1.png'); pg.click('#go')
    r=pg.evaluate("""()=>{const y=__ypsi,p=y.pl,W=y.W,out=[],S=1/30;let t=0;const key=(c,d)=>dispatchEvent(new KeyboardEvent(d?'keydown':'keyup',{code:c}));const tp=(x,z,yw,py)=>{Object.assign(p,{x,z,yaw:yw,speed:0,air:false,drone:false});p.y=py??W.floorAt(x,z,99)+.1};
      const walk=(tx,tz,max=40)=>{key('KeyW',1);let n=0;while(Math.hypot(tx-p.x,tz-p.z)>1.1&&n++<max*30){p.yaw=Math.atan2(-(tx-p.x),-(tz-p.z));y.frame(S,t+=S)}key('KeyW',0);return Math.hypot(tx-p.x,tz-p.z)};
      // lanterns: approach from 4 sides, 5 m out
      W.LANTERNS.forEach((l,i)=>{let best=1e9;for(let a=0;a<8&&best>1.4;a++){const x=l[0]+5*Math.cos(a*.785),z=l[1]+5*Math.sin(a*.785);if(W.height(x,z)<-5.2&&l[3]==null)continue;tp(x,z,0,l[3]!=null?l[3]+.05:undefined);if(l[3]!=null&&W.floorAt(x,z,l[3]+.1)<-4.4)continue;best=Math.min(best,walk(l[0],l[1],8))}out.push(['lantern '+l[2],+best.toFixed(2)])});
      for(const s of W.STORIES){let ok=0;for(let a=0;a<8&&!ok;a++){tp(s.at[0]+4.5*Math.cos(a*.785),s.at[1]+4.5*Math.sin(a*.785),0,s.y!=null?s.y+.05:undefined);if(s.y!=null&&W.floorAt(p.x,p.z,s.y+.2)<-4.4)continue;walk(s.at[0],s.at[1],6);y.frame(S,t+=S);if(document.getElementById('hint').textContent.startsWith('Press E'))ok=1}out.push(['marker '+s.t,ok])}
      // long walks: street, bridge, down to the Tridge and through the park
      const path=(n,pts,py)=>{tp(...pts[0],0,py);let bad=null;for(const q of pts.slice(1)){const d=walk(...q,90);if(d>1.3){bad=[q,+d.toFixed(1),+p.x.toFixed(1),+p.z.toFixed(1),+p.y.toFixed(2)];break}}out.push(['path '+n,bad??'ok, height '+p.y.toFixed(2)])};
      path('Cross St to Huron St',[[94,-8.4],[60,-8.4],[-40,-8.4],[-70,-7.6],[-92,-6.2],[-130,-6.2],[-175,-6.2],[-300,-6]]);path('Riverside via Tridge',[[-75,19],[-80,24],[-88,30],[-97,24],[-124,2],[-157,26],[-176,80],[-200,220],[-216,310]]);path('Tridge to Frog Island',[[-157,26],[-124,1],[-103,-26],[-109,-44],[-113.5,-66],[-126,-100],[-143,-175]],-3.3);path('Freighthouse alley',[[0,-7.6],[0,-34],[0,-60],[-22,-80]]);
      // wall test: run straight at Sidetrack
      tp(88,7,Math.PI);key('KeyW',1);key('ShiftLeft',1);for(let i=0;i<90;i++)y.frame(S,t+=S);key('KeyW',0);key('ShiftLeft',0);out.push(['wall stops at z',+p.z.toFixed(2)]);
      tp(-130,6.2,Math.PI);key('KeyW',1);for(let i=0;i<60;i++){if(i==10)key('Space',1);if(i==14)key('Space',0);y.frame(S,t+=S)}key('KeyW',0);out.push(['bridge rail holds z',+p.z.toFixed(2)]);
      // train cycle
      let seen=0,closed=0,cross=0;y.life.wait=1;for(let i=0;i<30*100;i++){y.life.update(S,p,t+=S);if(y.life.trainPos){seen++;if(y.life.closed){closed++;for(const c of y.life.cars)if(c.li<2&&Math.abs(c.x-132.8)<4)cross++}}}out.push(['train frames',seen,'gates down',closed,'cars on crossing meanwhile',cross]);
      let hit=0;const L=y.life.cars;for(let i=0;i<30*120;i++){y.life.update(S,{x:0,z:300},t+=S);for(const a of L)for(const b of L)if(a!==b&&a.li<4&&b.li<4&&Math.hypot(a.x-b.x,a.z-b.z)<2.2)hit++}out.push(['car overlaps',hit,'stuck',L.filter(c=>c.v<.1).length]);return out}""")
    for x in r: print(*x)
    pg.evaluate("""()=>{const y=__ypsi;Object.assign(y.pl,{x:88,z:8.6,yaw:2.4,view:3,speed:0,pitch:-.02,y:.15});y.setQ(1);for(let i=0;i<40;i++)y.frame(.033,50+i*.033);y.draw()}"""); pg.keyboard.press('e'); pg.screenshot(path='shots/ui2.png'); pg.keyboard.press('e'); pg.keyboard.press('m'); pg.screenshot(path='shots/ui3.png'); print('errors:',errs or 'none'); b.close()
