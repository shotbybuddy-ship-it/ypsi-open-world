# Draws assets/street/signs.webp and signs.json: every real street name on a blade, plus stop, speed, parking, bus and other small plates, posters and news box fronts.
# Usage: python3 tools/street_signs.py <overpass-latin-700-normal.woff2>. Font: Overpass (SIL OFL 1.1). All artwork is original and generic.
import sys,json,math,io,re,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from fontTools.ttLib import TTFont
f=TTFont(sys.argv[1]); f.flavor=None; b=io.BytesIO(); f.save(b); F=lambda s:ImageFont.truetype(io.BytesIO(b.getvalue()),s)
W,H=2048,2048; A=Image.new('RGBA',(W,H),(0,0,0,0)); UV={}; cx=cy=rh=0; r=np.random.default_rng(4)
def add(name,im,pad=3):
    global cx,cy,rh; w,h=im.size
    if cx+w+pad>W: cx=0; cy+=rh+pad; rh=0
    assert cy+h<=H,(name,cy,h); A.paste(im,(cx,cy)); e=1.5; UV[name]=[round((cx+e)/W,5),round(1-(cy+h-e)/H,5),round((cx+w-e)/W,5),round(1-(cy+e)/H,5)]; cx+=w+pad; rh=max(rh,h)
def text(d,s,x,y,size,col,maxw=1e9,anchor='mm'):
    # condensed when too wide, like real blades
    ft=F(size); w=d.textlength(s,font=ft)
    if w<=maxw: d.text((x,y),s,font=ft,fill=col,anchor=anchor); return
    t=Image.new('L',(int(w)+8,int(size*1.5)),0); ImageDraw.Draw(t).text((4,size*.75),s,font=ft,fill=255,anchor='lm'); t=t.resize((int(maxw),t.height),Image.LANCZOS); d._image.paste(Image.new('RGBA',t.size,col),(int(x-maxw/2),int(y-t.height/2)),t)
def wear(im,amt=.10,streak=.10,seed=0):
    # fading, dirt streaks from the bolts and top edge, small scratches
    q=np.random.default_rng(seed+11); a=np.asarray(im).astype(np.float32); h,w=a.shape[:2]; n=np.asarray(Image.fromarray((q.random((max(2,h//28),max(2,w//28)))*255).astype(np.uint8)).resize((w,h),Image.BICUBIC)).astype(np.float32)/255-.5
    s=np.repeat(np.asarray(Image.fromarray((q.random((1,max(2,w//9)))*255).astype(np.uint8)).resize((w,1),Image.BICUBIC)).astype(np.float32)/255,h,0)*np.linspace(1,.4,h)[:,None]; g=a[...,:3].mean(2,keepdims=True); c=g+(a[...,:3]-g)*(1-amt*1.6); c=c*(1-streak*np.clip(s-.45,0,1)[...,None]*1.6+n[...,None]*amt)+6; c+=q.normal(0,2.2,(h,w,1)); a[...,:3]=c.clip(0,255); return Image.fromarray(a.astype(np.uint8))
def plate(w,h,bg,rad=10): im=Image.new('RGBA',(w,h),(0,0,0,0)); d=ImageDraw.Draw(im); d.rounded_rectangle((0,0,w-1,h-1),rad,fill=bg); return im,d
WH,BK,GR=(226,228,222,255),(28,28,28,255),(24,82,56,255)
add('white',Image.new('RGBA',(24,24),(255,255,255,255)))
D=json.load(open('data/world.json')); names=sorted({re.sub(r'^(.*) (St|Ave|Dr) ([NSEW])$',r'\3 \1 \2',x['n']) for x in D['roads'] if x['n']})
for i,n in enumerate(names):
    im,d=plate(384,64,GR,6); d.rounded_rectangle((3,3,380,60),5,outline=(205,214,205,255),width=2); m=re.match(r'^([NSEW]) (.*)$',n); m2=re.match(r'^(.*) (St|Ave|Dr|Ct|Pl)$',m[2] if m else n); x0=14
    if m: text(d,m[1],26,26,26,WH); x0=44
    x1=372
    if m2: text(d,m2[2],350,26,22,WH); x1=326
    body=(m2[1] if m2 else (m[2] if m else n)); text(d,body.upper(),(x0+x1)/2,34,46,WH,x1-x0-6); add('st:'+n,wear(im,.12,.13,i).resize((338,56),Image.LANCZOS))
# stop
def octo(s,bg,k): im=Image.new('RGBA',(s,s),(0,0,0,0)); d=ImageDraw.Draw(im); c=s/2; P=lambda q:[(c+q*math.cos(math.pi/8+i*math.pi/4),c+q*math.sin(math.pi/8+i*math.pi/4)) for i in range(8)]; R=c/math.cos(math.pi/8)*.995; d.polygon(P(R),fill=WH); d.polygon(P(R*.955),fill=bg); return im,d
im,d=octo(288,(158,28,30,255),0); text(d,'STOP',144,150,104,WH,236); add('stop',wear(im,.13,.16,1))
def speed(n): im,d=plate(200,256,WH,12); d.rounded_rectangle((7,7,192,248),9,outline=BK,width=4); text(d,'SPEED',100,48,46,BK,160); text(d,'LIMIT',100,92,46,BK,150); text(d,n,100,180,124,BK); add('speed'+n,wear(im,.10,.18,int(n)))
speed('25'); speed('35')
R_=(168,34,34,255)
im,d=plate(170,256,WH,10); d.rounded_rectangle((6,6,163,249),8,outline=R_,width=3); text(d,'NO',85,44,54,R_); text(d,'PARKING',85,92,36,R_,146); text(d,'THIS SIDE',85,132,26,R_,146); text(d,'OF STREET',85,162,26,R_,146); d.line((35,214,135,214),fill=R_,width=7); d.polygon([(22,214),(44,200),(44,228)],fill=R_); d.polygon([(148,214),(126,200),(126,228)],fill=R_); add('nopark',wear(im,.13,.2,5))
G_=(34,96,66,255); im,d=plate(170,256,WH,10); d.rounded_rectangle((6,6,163,249),8,outline=G_,width=3); text(d,'2 HR',85,50,58,G_,146); text(d,'PARKING',85,104,36,G_,146); text(d,'8AM - 5PM',85,150,27,G_,146); text(d,'MON - FRI',85,182,27,G_,146); add('park2',wear(im,.13,.2,6))
B_=(36,62,104,255); im,d=plate(170,256,B_,10); d.rounded_rectangle((26,24,143,136),14,fill=WH); d.rounded_rectangle((38,38,131,86),6,fill=B_); d.rectangle((38,94,131,112),fill=WH); [d.ellipse((x,104,x+18,122),fill=B_) for x in(42,109)]; text(d,'BUS',85,168,46,WH); text(d,'STOP',85,212,42,WH,140); add('bus',wear(im,.12,.14,7))
im=Image.new('RGBA',(256,256),(0,0,0,0)); d=ImageDraw.Draw(im); Y_=(196,158,44,255); d.polygon([(128,1),(254,128),(128,254),(1,128)],fill=Y_); d.line([(128,12),(244,128),(128,244),(12,128),(128,12)],fill=BK,width=4); d.ellipse((116,58,140,82),fill=BK); d.line((128,82,126,136),fill=BK,width=20); d.line((126,134,106,184),fill=BK,width=12); d.line((128,134,154,182),fill=BK,width=12); d.line((128,92,100,120),fill=BK,width=9); d.line((128,92,152,122),fill=BK,width=9); add('ped',wear(im,.13,.15,8))
im,d=plate(256,90,BK,6); d.polygon([(14,45),(60,18),(60,34),(238,34),(238,56),(60,56),(60,72)],fill=WH); text(d,'ONE WAY',150,46,24,BK); add('oneway',wear(im,.1,.12,9))
im,d=plate(96,96,(18,18,18,255),4); d.rounded_rectangle((34,38,66,84),8,fill=(255,255,255,255)); [d.rounded_rectangle((34+i*8,16+abs(i-1.5)*5,40+i*8,60),3,fill=(255,255,255,255)) for i in range(4)]; d.line((66,62,80,46),fill=(255,255,255,255),width=8); add('hand',im)
im,d=plate(96,96,(18,18,18,255),4); w_=(255,255,255,255); d.ellipse((42,8,58,24),fill=w_); d.line((50,26,48,54),fill=w_,width=12); d.line((48,54,34,86),fill=w_,width=8); d.line((49,54,64,84),fill=w_,width=8); d.line((50,30,34,50),fill=w_,width=6); d.line((50,30,66,48),fill=w_,width=6); add('walk',im)
# news box windows, posters, sandwich boards: made-up, plain local text
def paper(name,head,seed,tint=(222,219,208)):
    q=np.random.default_rng(seed); im,d=plate(200,230,tint+(255,),3); text(d,head,100,26,30,BK,184); d.line((10,46,190,46),fill=BK,width=2); g=int(q.integers(90,150)); d.rectangle((14,56,124,132),fill=(g,g-4,g-10,255)); d.polygon([(14,132),(50,96),(80,118),(100,92),(124,120),(124,132)],fill=(g-45,g-45,g-45,255))
    for y in range(58,220,7):
        for x0,x1 in((132,188),) if y<136 else((14,66),(73,125),(132,188)): d.line((x0,y,x0+(x1-x0)*q.uniform(.7,1),y),fill=(120,118,112,255),width=2)
    add(name,wear(im,.12,.1,seed))
paper('news0','The Daily',21); paper('news1','FREE HOMES',22,(214,205,160)); paper('news2','Weekly',23)
def poster(name,bg,lines,seed):
    im,d=plate(180,240,bg+(255,),2); q=np.random.default_rng(seed)
    for (s,y,z,c) in lines: text(d,s,90,y,z,c+(255,),160)
    a=wear(im,.28,.25,seed); add(name,a)
poster('post0',(206,200,182),[('LIVE',44,58,(40,40,44)),('MUSIC',92,46,(120,44,36)),('SATURDAY',150,28,(40,40,44)),('DOORS AT 8',186,22,(40,40,44))],31); poster('post1',(196,182,96),[('YARD',52,58,(36,36,40)),('SALE',108,58,(36,36,40)),('SAT 9 TO 3',176,28,(36,36,40))],32); poster('post2',(204,206,204),[('LOST CAT',40,36,(30,30,34)),('GREY TABBY',150,24,(30,30,34)),('CALL IF SEEN',184,20,(30,30,34))],33); poster('post3',(150,172,176),[('OPEN MIC',50,38,(24,34,48)),('THURSDAYS',98,28,(24,34,48)),('ALL WELCOME',188,22,(24,34,48))],34)
def board(name,lines,seed):
    im,d=plate(220,320,(44,46,44,255),6); d.rounded_rectangle((4,4,215,315),6,outline=(92,66,42,255),width=10)
    for s,y,z,c in lines: text(d,s,110,y,z,c+(235,),184)
    add(name,wear(im,.12,.05,seed))
board('board0',[('COFFEE',66,42,(222,220,208)),('SOUP',128,40,(206,170,110)),('SANDWICHES',188,28,(222,220,208)),('COME IN',256,34,(170,190,176))],41); board('board1',[('OPEN',70,58,(222,220,208)),('TODAY',134,46,(206,170,110)),('11 - 6',214,46,(222,220,208))],42)
im,d=plate(150,60,(190,188,180,255),4); text(d,'PAY HERE',75,30,28,(40,60,90,255),134); add('pay',wear(im,.1,.1,51))
im,d=plate(110,150,(214,190,60,255),4); d.polygon([(55,20),(98,96),(12,96)],outline=BK,width=5); d.polygon([(58,36),(44,66),(56,66),(50,90),(68,58),(56,58)],fill=BK); text(d,'WARNING',55,122,20,BK,98); add('volt',wear(im,.14,.2,52))
print('rows used',cy+rh,'cells',len(UV)); H2=1024 if cy+rh<=1024 else 2048 if cy+rh>1536 else 1536
k=H/H2; A=A.crop((0,0,W,H2)); UV={n:[a,round(1-(1-v0)*k,5),c,round(1-(1-v1)*k,5)] for n,(a,v0,c,v1) in UV.items()}
# spread colour under transparent parts
a=np.asarray(A).astype(np.float32); import cv2; m=(a[...,3:]>0).astype(np.float32); q=cv2.GaussianBlur(np.dstack([a[...,:3]*m,m]),(0,0),4); z=q[...,:3]/np.maximum(q[...,3:],1e-3); a[...,:3]=np.where(m>0,a[...,:3],z)
import os; os.makedirs('assets/street',exist_ok=True); cv2.imwrite('assets/street/signs.webp',a[...,[2,1,0,3]].clip(0,255).astype(np.uint8),[cv2.IMWRITE_WEBP_QUALITY,84]); json.dump(UV,open('assets/street/signs.json','w'),separators=(',',':')); print(os.path.getsize('assets/street/signs.webp')//1000,'KB',H2)
Image.alpha_composite(Image.new('RGBA',A.size,(120,130,140,255)),A).convert('RGB').save('/tmp/street/signs.jpg')
