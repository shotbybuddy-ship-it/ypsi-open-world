import json,cv2,numpy as np,sys
J=json.load(open('data/map.json')); x0,z0,x1,z1=map(float,sys.argv[1].split(',')); S=float(sys.argv[2]); W,H=int((x1-x0)*S),int((z1-z0)*S); im=np.full((H,W,3),(225,235,232),np.uint8); T=lambda p:np.array([[(a-x0)*S,(b-z0)*S] for a,b,*_ in p],np.int32)
for p in J['parks']: cv2.fillPoly(im,[T(p['p'])],(170,215,175))
for r in J['river']: cv2.polylines(im,[T(r['p'])],False,(200,130,40),3)
for r in J['roads']: cv2.polylines(im,[T(r['p'])],False,(120,120,120),max(1,int(7*S)))
for w in J['walks']: cv2.polylines(im,[T(w['p'])],False,(250,250,255) if w['t']=='sidewalk' else (0,200,255),1)
for b in J['buildings']: cv2.fillPoly(im,[T(b['p'])],(60,80,170) if b['nr'] else (150,165,190))
for r in J['rail']: cv2.polylines(im,[T(r['p'])],False,(0,0,0),2)
for r in J['trails']: cv2.polylines(im,[T(r['p'])],False,(200,60,200),1)
seen=set()
for r in J['roads']:
    if r['n'] and r['n'] not in seen and len(r['p'])>1:
        q=T(r['p'])[len(r['p'])//2]
        if 0<q[0]<W and 0<q[1]<H: seen.add(r['n']); cv2.putText(im,r['n'],tuple(int(a) for a in q),0,.42,(0,0,160),1,cv2.LINE_AA)
cv2.imwrite('shots/map.png',im)
