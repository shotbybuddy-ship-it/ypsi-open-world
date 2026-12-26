# Building parts: walls with real openings, windows, storefronts, cornices, houses.
import math, random
from geo import *
GL=lambda r,lit=.5,shop=0:(r.random(),lit*1.0,shop)
def arcpts(x0,x1,z,rise,n=8):
    if rise<=0: return [(x0,z),(x1,z)]
    w=(x1-x0)/2; R=(w*w+rise*rise)/(2*rise); cx=(x0+x1)/2; cz=z+rise-R; a=math.asin(min(1,w/R)); a=math.pi-a if rise>w else a
    return [(cx+R*math.sin(-a+2*a*i/n),cz+R*math.cos(-a+2*a*i/n)) for i in range(n+1)]
def wall(g,mat,col,x0,x1,z0,z1,ops):
    x=x0
    for o in sorted(ops):
        a,b,c,d,rise=o[:5]
        if a>x: g.poly(mat,[(x,0,z0),(a,0,z0),(a,0,z1),(x,0,z1)],col)
        if c>z0: g.poly(mat,[(a,0,z0),(b,0,z0),(b,0,c),(a,0,c)],col)
        A=arcpts(a,b,d,rise)
        for (p,q),(r,s) in zip(A,A[1:]): g.poly(mat,[(p,0,q),(r,0,s),(r,0,z1),(p,0,z1)],col)
        x=b
    if x<x1: g.poly(mat,[(x,0,z0),(x1,0,z0),(x1,0,z1),(x,0,z1)],col)
def window(g,r,o,mat,col,trim,hood='flat',hcol=(.62,.58,.5),lit=.45,panes=(2,1),rev=.17):
    a,b,c,d,rise=o; A=arcpts(a,b,d,rise)
    g.poly(mat,[(a,0,c),(a,rev,c),(a,rev,d),(a,0,d)],col); g.poly(mat,[(b,rev,c),(b,0,c),(b,0,d),(b,rev,d)],col)
    for (p,q),(s,t) in zip(A,A[1:]): g.poly(mat,[(p,0,q),(p,rev,q),(s,rev,t),(s,0,t)],col)
    g.poly('glass',[(a,rev-.02,c),(b,rev-.02,c)]+[(p,rev-.02,q) for p,q in A[::-1]],GL(r,lit))
    f=.065; y0,y1=rev-.09,rev-.02; ff=lambda *k:g.box('trim',*k,col=trim,skip='b')
    ff(a,y0,c,a+f,y1,d); ff(b-f,y0,c,b,y1,d); ff(a+f,y0,c,b-f,y1,c+f*1.3); m=(c+d+rise*.5)/2; ff(a+f,y0+.02,m-.035,b-f,y1,m+.035)
    if rise<=0: ff(a+f,y0,d-f,b-f,y1,d)
    else:
        B=[((p-(a+b)/2)*(1-2*f/(b-a))+(a+b)/2,q-f*1.1) for p,q in A]
        for i in range(len(A)-1): g.poly('trim',[(B[i][0],y0,B[i][1]),(B[i+1][0],y0,B[i+1][1]),(A[i+1][0],y0,A[i+1][1]),(A[i][0],y0,A[i][1])],trim)
    for i in range(1,panes[0]): x=a+(b-a)*i/panes[0]; ff(x-.018,y0+.03,c,x+.018,y1,d+rise*.93)
    for i in range(1,panes[1]):
        for (u,v) in ((c,m),(m,d)): z=u+(v-u)*i/panes[1]; ff(a+f,y0+.03,z-.015,b-f,y1,z+.015)
    g.box('trim',a-.1,-.09,c-.14,b+.1,rev-.03,c,hcol)
    if hood=='flat': g.box('trim',a-.12,-.05,d,b+.12,.02,d+.24,hcol)
    elif hood in('arch','cap'):
        t=.2; pr=.1 if hood=='arch' else .16; cx=(a+b)/2; O=[(cx+(p-cx)*(1+2*t/(b-a)),d+(q-d)*(1+t/max(rise,.35))+(t if hood=='cap' else t*.3)) for p,q in A]
        A2=[(A[0][0],A[0][1]-.28)]+A+[(A[-1][0],A[-1][1]-.28)]; O=[(O[0][0],A[0][1]-.28)]+O+[(O[-1][0],A[-1][1]-.28)]
        for i in range(len(A2)-1):
            p,q,u,v=A2[i],A2[i+1],O[i],O[i+1]
            g.poly('trim',[(p[0],-pr,p[1]),(q[0],-pr,q[1]),(v[0],-pr,v[1]),(u[0],-pr,u[1])],hcol); g.poly('trim',[(u[0],-pr,u[1]),(v[0],-pr,v[1]),(v[0],0,v[1]),(u[0],0,u[1])],hcol); g.poly('trim',[(q[0],-pr,q[1]),(p[0],-pr,p[1]),(p[0],0,p[1]),(q[0],0,q[1])],hcol)
def cornice(g,W,z,kind,col,wmat,wcol):
    if kind=='bracket':
        g.box('trim',-.05,-.10,z-.85,W+.05,.1,z-.05,col); g.box('trim',-.12,-.18,z-.95,W+.12,.1,z-.83,col)
        n=max(3,round(W/.95)); 
        for i in range(n+1):
            x=.12+(W-.24)*i/n
            for dx in (-.11,.11): g.box('trim',x+dx-.06,-.52,z-.28,x+dx+.06,-.1,z-.02,col); g.box('trim',x+dx-.05,-.3,z-.7,x+dx+.05,-.1,z-.28,col)
        g.box('trim',-.3,-.72,z-.03,W+.3,.2,z+.12,col); g.box('trim',-.36,-.80,z+.12,W+.36,.2,z+.24,col)
    elif kind=='corbel':
        for i in range(3): g.box(wmat,-.0,-.05*(i+1),z-.55+.14*i,W,.02,z-.41+.14*i,wcol,skip='b')
        n=round(W/.42)
        for i in range(n): x=(i+.5)*W/n; g.box(wmat,x-.1,-.13,z-.72,x+.1,.01,z-.5,wcol,skip='b')
        g.box('trim',-.03,-.22,z-.13,W+.03,.3,z,col)
    else: g.box('trim',-.03,-.10,z-.2,W+.03,.3,z,col)
def storefront(g,r,W,h,col,trim,sign=None,scol=(.9,.85,.7),font=None,awn=None,door=None):
    g.box('trim',0,-.10,h-.72,W,.3,h-.16,col); g.box('trim',-.04,-.32,h-.16,W+.04,.25,h-.02,trim); g.box('trim',-.02,-.2,h-.24,W+.02,.2,h-.16,trim); g.box('trim',-.02,-.16,h-.80,W+.02,.2,h-.72,trim)
    if sign: g.text('trim',sign,W/2,-.115,h-.45,.38,scol,font,.012,W*.86)
    n=max(1,round(W/3.9)); bw=W/n; dn=door if door is not None else n//2; top=h-.80
    for i in range(n+1): x=min(max(i*bw,.17),W-.17); g.box('trim',x-.17,-.09,0,x+.17,.35,top,col); g.box('trim',x-.21,-.13,0,x+.21,.35,.28,trim)
    for i in range(n):
        a,b=i*bw+.17,(i+1)*bw-.17; tr=top-.62
        g.box('trim',a,.05,tr-.05,b,.2,tr+.05,trim)
        if i==dn:
            m=(a+b)/2; dw=.55; g.poly('concrete',[(a,0,.03),(b,0,.03),(b,1.3,.05),(a,1.3,.05)],(.8,.8,.8))
            for (p,q,s) in ((a,m-dw,1),(b,m+dw,-1)):
                w0=[(p,.12,.55),(q,1.2,.55),(q,1.2,tr-.05),(p,.12,tr-.05)]; w1=[(p,.12,0),(q,1.2,0),(q,1.2,.55),(p,.12,.55)]
                if s<0: w0=w0[::-1]; w1=w1[::-1]
                g.poly('glass',w0,GL(r,.9,1)); g.poly('trim',w1,col)
            g.poly('trim',[(a,.1,tr-.05),(a,1.2,tr-.05),(b,1.2,tr-.05),(b,.1,tr-.05)],trim)
            for x in (m-dw,m+dw): g.box('trim',x-.05,1.12,0,x+.05,1.3,tr,trim)
            g.box('trim',m-dw,1.22,0,m+dw,1.28,.75,scol if r.random()<.0 else trim); g.box('trim',m-dw,1.22,2.15,m+dw,1.28,2.25,trim); g.poly('glass',[(m-dw,1.25,.75),(m+dw,1.25,.75),(m+dw,1.25,tr),(m-dw,1.25,tr)],GL(r,.9,1)); g.box('metal',m+dw-.16,1.14,1,m+dw-.12,1.2,1.35,(.6,.5,.3))
        else:
            g.box('trim',a,.02,0,b,.2,.55,col); g.box('trim',a+.12,-.015,.1,b-.12,.03,.45,trim); g.box('trim',a,-.04,.55,b,.2,.62,trim); g.poly('glass',[(a,.12,.62),(b,.12,.62),(b,.12,tr),(a,.12,tr)],GL(r,.9,1)); m=(a+b)/2; g.box('trim',m-.03,.06,.62,m+.03,.14,tr,trim)
        g.poly('glass',[(a,.12,tr),(b,.12,tr),(b,.12,top),(a,.12,top)],GL(r,.9,1))
        for j in range(1,4): x=a+(b-a)*j/4; g.box('trim',x-.02,.07,tr,x+.02,.14,top,trim)
    if awn:
        z=h-.85; e=1.55; k=int(W/.45)
        for i in range(k):
            x0,x1=.1+(W-.2)*i/k,.1+(W-.2)*(i+1)/k; c=awn[i%len(awn)]
            g.poly('cloth',[(x0,-e,z-.75),(x1,-e,z-.75),(x1,-.1,z),(x0,-.1,z)],c); g.poly('cloth',[(x0,-e,z-1.0),(x1,-e,z-1.0),(x1,-e,z-.75),(x0,-e,z-.75)],c)
def commercial(g,r,W,D,st,wmat='brick',wcol=(1,1,1),trim=(.7,.66,.55),scol=(.1,.14,.12),win='arch',hood='arch',corn='bracket',fh=3.7,gh=4.1,sign=None,font=None,awn=None,bays=None,backwin=True,sidewin='',shop=True,panes=(2,1),hcol=None,door=None):
    H=gh+fh*(st-1)+(1.15 if corn=='bracket' else .95); hcol=hcol or trim; n=bays or max(2,round(W/2.35)); bw=W/n
    if shop: storefront(g,r,W,gh,scol,trim,sign,(.93,.88,.72),font,awn,door)
    for f in range(st-1):
        z0=gh+f*fh; k=1-.07*f; ww=min(1.12,bw*.5); hgt=2.15*k; c=z0+.85; rise=dict(arch=ww/2*.98,seg=.2,flat=0)[win]; ops=[(bw*(i+.5)-ww/2,bw*(i+.5)+ww/2,c,c+hgt-rise,rise) for i in range(n)]
        wall(g,wmat,wcol,0,W,z0,z0+fh if f<st-2 else H,ops)
        for o in ops: window(g,r,o,wmat,wcol,trim,hood,hcol,panes=panes)
    if st==1: g.poly(wmat,[(0,0,gh),(W,0,gh),(W,0,H),(0,0,H)],wcol)
    cornice(g,W,H,corn,trim,wmat,wcol)
    # sides, back, roof
    def side(rot,x,y,L,wins):
        g.push(x,y,0,rot); ops=[]
        for f in range(st):
            z0=-1.5 if f==0 else gh+(f-1)*fh; z1=gh+f*fh if f<st-1 else H; o=[]
            if wins and (f>0 or wins=='b'):
                m=max(1,int(L/3.6)); base=0 if f==0 else z0; o=[(L*(i+.5)/m-.5,L*(i+.5)/m+.5,base+1.0,base+2.75,.14) for i in range(m)]
            wall(g,wmat,tuple(q*.93 for q in wcol),0,L,z0,z1,o)
            for q in o: window(g,r,q,wmat,wcol,trim,'none' if wmat=='brick' else 'flat',hcol,panes=(2,1))
        g.pop()
    side(math.pi/2,W,0,D,'w' if 'r' in sidewin else ''); side(math.pi,W,D,W,'b' if backwin else ''); side(-math.pi/2,0,D,D,'w' if 'l' in sidewin else '')
    rz=H-.7; g.poly('tar',[(0,0,rz),(W,0,rz),(W,D,rz),(0,D,rz)],(.5,.5,.5)); t=.28
    for q in ((0,0,W,t),(0,D-t,W,D),(0,t,t,D-t),(W-t,t,W,D-t)): g.box(wmat,q[0],q[1],rz-.05,q[2],q[3],H,wcol,skip='d'); 
    for q in ((-.03,D-t,W+.03,D+.03),(-.03,t,t,D-t),(W-t,t,W+.03,D-t)): g.box('trim',q[0],q[1],H,q[2],q[3],H+.07,(.45,.44,.42))
    for i in range(r.randint(1,3)): x,y=r.uniform(1.5,W-2),r.uniform(D*.45,D-2.5); g.cbox('metal',x,y,rz,1.3,1.1,.95,(.62,.63,.62)); g.cyl('metal',x,y,rz+.95,.4,.08,10,(.3,.3,.3))
    if r.random()<.8: x=r.choice([.45,W-.45]); y=r.uniform(D*.3,D*.7); g.cbox('brick',x,y,rz,.8,1.2,1.9,(.9,.9,.9)); g.cbox('trim',x,y,rz+1.9,.95,1.35,.12,(.5,.48,.45))
    return H
def gable(g,x0,x1,y0,y1,z,rise,over=.45,mat='shingle',col=(1,1,1),wmat='siding',wcol=(1,1,1),axis='y',ends=True,trim=(1,1,1)):
    if axis=='x':
        cx,cy=(x0+x1)/2,(y0+y1)/2; g.push(cx,cy,0,math.pi/2); gable(g,-(y1-y0)/2,(y1-y0)/2,-(x1-x0)/2,(x1-x0)/2,z,rise,over,mat,col,wmat,wcol,'y',ends,trim); g.pop(); return
    cx=(x0+x1)/2; w=(x1-x0)/2; s=rise/w; e=over; zt=z+rise+.12; ze=z-e*s+.12; a,b=y0-e,y1+e
    g.poly(mat,[(x0-e,b,ze),(x0-e,a,ze),(cx,a,zt),(cx,b,zt)],col); g.poly(mat,[(x1+e,a,ze),(x1+e,b,ze),(cx,b,zt),(cx,a,zt)],col)
    g.poly('trim',[(x0-e,a,ze-.13),(x0-e,b,ze-.13),(cx,b,zt-.13),(cx,a,zt-.13)],trim); g.poly('trim',[(x1+e,b,ze-.13),(x1+e,a,ze-.13),(cx,a,zt-.13),(cx,b,zt-.13)],trim)
    for y,f in ((a,1),(b,-1)):
        for q in ([(x0-e,y,ze-.18),(cx,y,zt-.18),(cx,y,zt+.03),(x0-e,y,ze+.03)],[(cx,y,zt-.18),(x1+e,y,ze-.18),(x1+e,y,ze+.03),(cx,y,zt+.03)]): g.poly('trim',q if f>0 else q[::-1],trim)
    for x,f in ((x0-e,1),(x1+e,-1)): q=[(x,b,ze-.18),(x,a,ze-.18),(x,a,ze+.02),(x,b,ze+.02)]; g.poly('trim',q if f>0 else q[::-1],trim)
    if ends: g.poly(wmat,[(x0,y0,z),(x1,y0,z),(cx,y0,z+rise)],wcol); g.poly(wmat,[(x1,y1,z),(x0,y1,z),(cx,y1,z+rise)],wcol)
def hip(g,x0,x1,y0,y1,z,rise,over=.6,col=(1,1,1),trim=(1,1,1)):
    x0-=over;x1+=over;y0-=over;y1+=over; w=min(x1-x0,y1-y0)/2; cx,cy=(x0+x1)/2,(y0+y1)/2
    if x1-x0>=y1-y0: a,b=(x0+w,cy,z+rise),(x1-w,cy,z+rise)
    else: a,b=(cx,y0+w,z+rise),(cx,y1-w,z+rise)
    A,B,C_,D=(x0,y0,z),(x1,y0,z),(x1,y1,z),(x0,y1,z); g.poly('trim',[D,C_,B,A],trim)
    for q in (([A,B,b,a],[C_,D,a,b],[B,C_,b],[D,A,a]) if x1-x0>=y1-y0 else ([A,B,a],[C_,D,b],[B,C_,b,a],[D,A,a,b])): g.poly('shingle',q,col)
    for q in ((x0,y0,x1,y0+.03),(x0,y1-.03,x1,y1),(x0,y0,x0+.03,y1),(x1-.03,y0,x1,y1)): g.box('trim',q[0],q[1],z-.16,q[2],q[3],z+.02,trim)
def house(g,seed,kind):
    r=random.Random(seed); T=(.86,.85,.80); W,D={'gable':(7.4,10.5),'four':(8.8,9.2),'cot':(8.2,8.2),'ell':(8.0,11.5),'side':(10,7.6),'brickh':(9,10)}[kind]; st=1 if kind=='cot' else 2; fz=.75; fh=2.95; H=fz+fh*st; wm='brick' if kind=='brickh' else 'siding'; wc=(1,1,1); x0,x1,y0,y1=-W/2,W/2,-D/2,D/2
    for k,(rot,x,y,L) in enumerate(((0,x0,y0,W),(math.pi/2,x1,y0,D),(math.pi,x1,y1,W),(-math.pi/2,x0,y1,D))):
        g.push(x,y,0,rot); g.box('stone',-.04,-.05,-1.4,L+.04,.05,fz,(.72,.72,.74),skip='bd')
        for f in range(st):
            z=fz+f*fh; n=max(2,int(L/2.7)); ops=[]
            for i in range(n):
                xm=L*(i+.5)/n
                if k==0 and f==0 and i==n-1: continue
                if k in(1,3) and r.random()<.22: continue
                ops.append((xm-.46,xm+.46,z+.75,z+2.4,0))
            wall(g,wm,wc,0,L,z,z+fh,ops)
            for o in ops: window(g,r,o,wm,wc,T,'flat',T,lit=.5,panes=(2 if kind!='cot' else 3,1),rev=.09 if wm=='siding' else .16)
            if k==0 and f==0: xm=L*(n-.5)/n; g.box('door',xm-.48,-.03,z,xm+.48,.02,z+2.15,(1,1,1)); g.poly('glass',[(xm-.3,-.04,z+1.15),(xm+.3,-.04,z+1.15),(xm+.3,-.04,z+1.95),(xm-.3,-.04,z+1.95)],GL(r,.8)); [g.box('trim',*q,col=T) for q in ((xm-.62,-.06,z,xm-.48,.02,z+2.28),(xm+.48,-.06,z,xm+.62,.02,z+2.28),(xm-.66,-.08,z+2.15,xm+.66,.02,z+2.32))]; dx=x0+xm
        g.pop()
    if wm=='siding':
        for x in (x0,x1):
            for y in (y0,y1): g.cbox('trim',x,y,fz,.2,.2,H-fz,T)
    # porch
    pd=2.1; pw0,pw1=(x0,x1) if kind in('four','ell','cot') else (dx-1.7,min(x1,dx+1.3)); ph=fz+2.55
    g.box('wood',pw0,y0-pd,fz-.16,pw1,y0,fz-.02,(.8,.8,.8)); g.box('trim',pw0+.05,y0-pd+.05,-.6,pw1-.05,y0-.05,fz-.16,(.42,.42,.40)); np_=max(2,round((pw1-pw0)/2.6)+1)
    for i in range(np_): x=pw0+.14+(pw1-pw0-.28)*i/(np_-1); g.cyl('trim',x,y0-pd+.16,fz,.085,2.4,8,T); g.cbox('trim',x,y0-pd+.16,fz,.24,.24,.3,T); g.cbox('trim',x,y0-pd+.16,fz+2.3,.26,.26,.14,T)
    g.box('trim',pw0,y0-pd,ph-.12,pw1,y0-pd+.2,ph+.12,T); g.poly('shingle',[(pw0-.3,y0-pd-.35,ph+.1),(pw1+.3,y0-pd-.35,ph+.1),(pw1+.3,y0,ph+.85),(pw0-.3,y0,ph+.85)]); g.poly('trim',[(pw0-.3,y0,ph+.1),(pw1+.3,y0,ph+.1),(pw1+.3,y0-pd-.35,ph+.05),(pw0-.3,y0-pd-.35,ph+.05)],T); g.box('trim',pw0-.3,y0-pd-.37,ph-.02,pw1+.3,y0-pd-.32,ph+.12,T)
    for s,x in ((1,pw0-.3),(-1,pw1+.3)): q=[(x,y0,ph),(x,y0-pd-.35,ph),(x,y0-pd-.35,ph+.1),(x,y0,ph+.85)]; g.poly('trim',q if s>0 else q[::-1],T)
    for a,b in ((pw0,dx-.75),(dx+.75,pw1)):
        if b-a>.5:
            g.box('trim',a,y0-pd+.12,fz+.82,b,y0-pd+.2,fz+.9,T); g.box('trim',a,y0-pd+.13,fz+.12,b,y0-pd+.19,fz+.18,T); m=int((b-a)/.16)
            for i in range(m): x=a+(b-a)*(i+.5)/m; g.box('trim',x-.02,y0-pd+.14,fz+.18,x+.02,y0-pd+.18,fz+.82,T,skip='td')
    for i in range(4): g.box('concrete',dx-.7,y0-pd-.3*(i+1),-.5,dx+.7,y0-pd-.3*i,fz-.18*(i+1),(.9,.9,.9))
    if kind in('gable','cot'): gable(g,x0,x1,y0,y1,H,W*.42,trim=T)
    elif kind=='ell': gable(g,x0,x1,y0,y1,H,W*.42,trim=T); gable(g,x0-.9,x1+.9,-1.5,3.2,H,W*.36,.35,axis='x',trim=T); [g.box('siding',a,-1.5,fz,b,3.2,H,(1,1,1)) for a,b in ((x0-.9,x0),(x1,x1+.9))]
    elif kind=='side': gable(g,x0,x1,y0,y1,H,D*.4,axis='x',trim=T)
    else: hip(g,x0,x1,y0,y1,H,2.5,trim=T)
    if kind in('gable','ell'): o=(-.4,.4,H+.7,H+1.75,.35); g.push(0,y0-.015); window(g,r,o,'siding',(1,1,1),T,'none',T,rev=.02); g.pop()
    if kind=='four': g.push(0,y0+1.0); g.box('siding',-1.1,0,H+.3,1.1,2.4,H+1.7,(1,1,1)); g.push(0,-.02); [window(g,r,(a,a+.75,H+.65,H+1.5,0),'siding',(1,1,1),T,'none',T,rev=.02) for a in(-.85,.1)]; g.pop(); hip(g,-1.1,1.1,0,2.4,H+1.7,.8,.3,trim=T); g.pop()
    cx=x1-1.6; g.cbox('brick',cx,y1*.35,H-.5,.75,.6,{'cot':4.2}.get(kind,4.0),(.85,.8,.8)); g.cbox('trim',cx,y1*.35,H-.5+{'cot':4.2}.get(kind,4.0),.88,.72,.1,(.5,.48,.45))
    return W,D
