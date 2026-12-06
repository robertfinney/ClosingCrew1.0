import math, zlib, struct
SX0,SX1,SY0,SY1=1469.,1718.,196.,389.
TI,TH,PAD,LEAD,GAP,SPACE=13.,3.3,0.06,1.52,0.2,0.42
def seg(L,x,top,ax,ay,bx,by): L.append((x+ax,top+ay,x+bx,top+by))
def arc(L,x,top,cx,cy,r,a0,a1,n=16):
    for i in range(n):
        t0=math.radians(a0+(a1-a0)*i/n); t1=math.radians(a0+(a1-a0)*(i+1)/n)
        seg(L,x,top,cx+r*math.cos(t0),cy+r*math.sin(t0),cx+r*math.cos(t1),cy+r*math.sin(t1))
def glyph(L,ch,x,top):
    if ch=='S': arc(L,x,top,.28,.25,.25,-25,-270); arc(L,x,top,.28,.75,.25,-90,155); return .56
    if ch=='h': seg(L,x,top,0,0,0,1); arc(L,x,top,.21,.62,.21,180,360); seg(L,x,top,.42,.62,.42,1); return .42
    if ch=='o': arc(L,x,top,.27,.70,.28,0,360); return .55
    if ch=='p': seg(L,x,top,0,.42,0,1.3); arc(L,x,top,.25,.70,.26,0,360); return .51
    if ch=='N': seg(L,x,top,0,1,0,0); seg(L,x,top,0,0,.58,1); seg(L,x,top,.58,1,.58,0); return .58
    if ch=='D': seg(L,x,top,0,0,0,1); seg(L,x,top,0,0,.18,0); seg(L,x,top,0,1,.18,1); arc(L,x,top,.18,.5,.5,-90,90); return .68
    if ch=='r': seg(L,x,top,0,.42,0,1); arc(L,x,top,.25,.68,.25,180,290); return .36
def line(L,text,top):
    x=0.
    for i,ch in enumerate(text):
        if ch==' ': x+=SPACE; continue
        x+=glyph(L,ch,x,top)+(GAP if i<len(text)-1 and text[i+1]!=' ' else 0)
def bounds(L):
    return (min(min(s[0],s[2]) for s in L),min(min(s[1],s[3]) for s in L),max(max(s[0],s[2]) for s in L),max(max(s[1],s[3]) for s in L))
def new_layout():
    t=[];b=[]; line(t,"Shop N",0); line(b,"Drop",LEAD)
    tx0,ty0,tx1,ty1=bounds(t); bx0,by0,bx1,by1=bounds(b)
    bw=max(tx1-tx0,bx1-bx0); y0=min(ty0,by0); y1=max(ty1,by1)
    inX=TI+2*TH+PAD*(SX1-SX0); inY=TI+2*TH+PAD*(SY1-SY0)
    u=min((SX1-SX0-2*inX)/bw,(SY1-SY0-2*inY)/(y1-y0))
    cx=(SX0+SX1)/2; cy=(SY0+SY1)/2; my=(y0+y1)/2
    out=[]
    for L,(a0,a1) in ((t,(tx0,tx1)),(b,(bx0,bx1))):
        ox=cx-(a0+a1)/2*u; oy=cy-my*u
        out+= [(ox+s[0]*u,oy+s[1]*u,ox+s[2]*u,oy+s[3]*u) for s in L]
    return out,u
def old_layout():
    out=[]
    for text,top in (("Shop N",236.),("Drop",306.)):
        w=0
        for i,ch in enumerate(text):
            w+= SPACE if ch==' ' else glyph([],ch,0,0)+(GAP if i<len(text)-1 and text[i+1]!=' ' else 0)
        x=(1469+1718)/2-w*46/2
        for i,ch in enumerate(text):
            if ch==' ': x+=SPACE*46; continue
            L=[]; adv=glyph(L,ch,0,0); out+=[(x+s[0]*46,top+s[1]*46,x+s[2]*46,top+s[3]*46) for s in L]
            x+=(adv+(GAP if i<len(text)-1 and text[i+1]!=' ' else 0))*46
    return out
def sdseg(x,y,s):
    ax,ay,bx,by=s; px,py,dx,dy=x-ax,y-ay,bx-ax,by-ay
    t=max(0,min(1,(px*dx+py*dy)/(dx*dx+dy*dy))); px-=dx*t; py-=dy*t; return math.hypot(px,py)
def sdbox(x,y,x0,y0,x1,y1,r):
    qx=abs(x-(x0+x1)/2)-(x1-x0)/2+r; qy=abs(y-(y0+y1)/2)-(y1-y0)/2+r
    return math.hypot(max(qx,0),max(qy,0))+min(max(qx,qy),0)-r
new,u=new_layout(); old=old_layout()
print("unit",u)
for name,L,sy0 in (("old",old,216.),("new",new,196.)):
    x0,y0,x1,y1=bounds(L)
    print(name,"strokes x %.1f-%.1f y %.1f-%.1f"%(x0,x1,y0,y1))
    # clear gap from stroke edge (3.3) to border tube inner edge (inset 13 + 3.3)
    print("  gaps L %.1f R %.1f T %.1f B %.1f"%(x0-3.3-(SX0+16.3), (SX1-16.3)-(x1+3.3), y0-3.3-(sy0+16.3), (SY1-16.3)-(y1+3.3)))
# test point
x,y=0.83*1920,0.285*1080
d=min(sdseg(x,y,s) for s in new); d=min(d,abs(sdbox(x,y,SX0+TI,SY0+TI,SX1-TI,SY1-TI,8)))
print("test point tube dist",d)
# render previews
def clamp(v): return max(0.,min(1.,v))
def lerp(a,b,t): return tuple(a[i]+(b[i]-a[i])*t for i in range(3))
def render(L,sy0,s,fn):
    X0,X1,Y0,Y1=SX0-10,SX1+10,sy0-10,SY1+10
    W=int((X1-X0)*s); H=int((Y1-Y0)*s); rows=[]
    for j in range(H):
        r=bytearray([0])
        for i in range(W):
            x=X0+(i+.5)/s; y=Y0+(j+.5)/s
            c=(0.03,0.03,0.04)
            ds=sdbox(x,y,SX0,sy0,SX1,SY1,12)
            if ds<1:
                t=abs(sdbox(x,y,SX0+TI,sy0+TI,SX1-TI,SY1-TI,8))
                for sg in L:
                    if abs(x-(sg[0]+sg[2])/2)<40 and abs(y-(sg[1]+sg[3])/2)<40: t=min(t,sdseg(x,y,sg))
                g=.14+.55*math.exp(-t/6)
                k=(0.2+g,0.035+0.227*g,0.03+0.165*g)
                k=lerp(k,(1,.227,.165),clamp((3.3-t)*s+.5)); k=lerp(k,(1,.93,.88),clamp((1.1-t)*s+.5))
                a=clamp(.5-ds*s); c=lerp(c,k,a); kk=a*clamp((ds+4)*s+.5); c=lerp(c,(0.082,0.067,0.047),kk)
            r+=bytes(int(clamp(v)**(1/1.0)*255) for v in c)
        rows.append(bytes(r))
    raw=b"".join(rows)
    def chunk(t,d): return struct.pack(">I",len(d))+t+d+struct.pack(">I",zlib.crc32(t+d)&0xffffffff)
    open(fn,"wb").write(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",W,H,8,2,0,0,0))+chunk(b"IDAT",zlib.compress(raw,9))+chunk(b"IEND",b""))
import sys
if len(sys.argv)>1:
    render(old,216.,2,"Documentation/Pipelines/StyleGuide/Juice2/R8_Previews/Sign_Before_2x.png"); render(new,196.,2,"Documentation/Pipelines/StyleGuide/Juice2/R8_Previews/Sign_After_2x.png")
