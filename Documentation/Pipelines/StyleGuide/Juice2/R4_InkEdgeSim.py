# R4 (LEV-100) CPU check of the ink-edge maths: the old symmetric cross vs the new Mobile 1 px rule (_INK_ONE_PX),
# on a synthetic scene at the game camera (pitch 40, yaw 45), with float and 16-bit depth. Pure Python, no numpy.
# Run: python3 R4_InkEdgeSim.py   (prints ink pixel counts and a histogram of run lengths; 1 = a 1 px line)
import math
H,W=270,480    # a 270 x 480 crop of the screen
mpp=14.0/1080  # metres per pixel: ortho 7 at 1080p (use 11.0/1080 for ortho 5.5)
pitch=math.radians(40); yaw=math.radians(45)
def v(a,b,c): return (a,b,c)
def add(a,b): return tuple(x+y for x,y in zip(a,b))
def mul(a,s): return tuple(x*s for x in a)
fwd=(math.cos(pitch)*math.sin(yaw), -math.sin(pitch), math.cos(pitch)*math.cos(yaw))
right=(math.cos(yaw),0,-math.sin(yaw))
up=(fwd[1]*right[2]-fwd[2]*right[1], fwd[2]*right[0]-fwd[0]*right[2], fwd[0]*right[1]-fwd[1]*right[0])
if up[1]<0: up=mul(up,-1)
eye=mul(fwd,-50)
boxes=[((-1,0,-0.5),(0.6,1.6,0.5)),((0.9,0,0.6),(1.4,0.15,1.3)),((-0.6,1.6,-0.2),(-0.5,1.7,-0.1)),((1.2,0,-1.0),(1.25,2.0,-0.95)),((-1.6,0,0.8),(-0.8,0.05,1.4))]
def trace(o,d):
    best=1e9
    if d[1]<0: best=-o[1]/d[1]
    for mn,mx in boxes:
        tmin,tmax=-1e9,1e9
        for i in range(3):
            if abs(d[i])<1e-12:
                if o[i]<mn[i] or o[i]>mx[i]: tmin,tmax=1,0
                continue
            t1=(mn[i]-o[i])/d[i]; t2=(mx[i]-o[i])/d[i]
            tmin=max(tmin,min(t1,t2)); tmax=min(tmax,max(t1,t2))
        if tmax>=tmin and 0<tmin<best: best=tmin
    return min(best,200.0)
D=[[trace(add(add(eye,mul(right,(x+0.5-W/2)*mpp)),mul(up,(y+0.5-H/2)*mpp)),fwd) for x in range(W)] for y in range(H)]
def q16(D,near=0.3,far=150.0):
    return [[near+round(min(max((d-near)/(far-near),0),1)*65535)/65535*(far-near) for d in row] for row in D]
def ramp(x,t): return min(max((x-t)/(t*0.5),0),1)
def mk(D):
    def at(y,x): return D[min(max(y,0),H-1)][min(max(x,0),W-1)]
    return at
def old(D,dt=0.1,ct=0.35):
    at=mk(D); E=[[0]*W for _ in range(H)]
    for y in range(H):
        for x in range(W):
            dc,dl,dr,dd,du=at(y,x),at(y,x-1),at(y,x+1),at(y-1,x),at(y+1,x)
            e=ramp(max(abs(dl-dc),abs(dr-dc),abs(dd-dc),abs(du-dc)),dt)
            if dc<199:
                inX=1 if x-1>=0 and x+1<W else 0; inY=1 if y-1>=0 and y+1<H else 0
                fold=max(inX*abs(dl+dr-2*dc),inY*abs(dd+du-2*dc))/mpp
                e=max(e,ramp(fold,ct))
            E[y][x]=e
    return E
def new(D,dt=0.1,ct=0.35):
    at=mk(D); E=[[0]*W for _ in range(H)]
    for y in range(H):
        for x in range(W):
            dc,dl,dr,dd,du=at(y,x),at(y,x-1),at(y,x+1),at(y-1,x),at(y+1,x)
            e=ramp(max(dl-dc,dr-dc,dd-dc,du-dc),dt)
            if dc<199:
                dll,ddd=at(y,x-2),at(y-2,x)
                inX=1 if x-2>=0 and x+1<W else 0; inY=1 if y-2>=0 and y+1<H else 0
                fx=1 if (abs(dl-dc)<dt and abs(dr-dc)<dt and abs(dll-dl)<dt) else 0
                fy=1 if (abs(dd-dc)<dt and abs(du-dc)<dt and abs(ddd-dd)<dt) else 0
                cx=inX*fx*ramp(abs(dl+dr-2*dc)/mpp,ct)*(1-ramp(abs(dll+dc-2*dl)/mpp,ct))
                cy=inY*fy*ramp(abs(dd+du-2*dc)/mpp,ct)*(1-ramp(abs(ddd+dc-2*dd)/mpp,ct))
                e=max(e,cx,cy)
            E[y][x]=e
    return E
def stats(E):
    m=[[v>0.5 for v in row] for row in E]; runs={}
    for arr in (m,[list(c) for c in zip(*m)]):
        for row in arr:
            n=0
            for b in row+[False]:
                if b: n+=1
                elif n: runs[n]=runs.get(n,0)+1; n=0
    return sum(sum(r) for r in m), dict(sorted(runs.items())[:8])
import sys
for name,f in (('old',old),('new',new)):
    for qn,DD in (('f32',D),('d16',q16(D))):
        for ct in (0.35,0.6):
            E=f(DD,ct=ct); n,r=stats(E); print(name,qn,'ct',ct,'ink',n,'runs',r)
# ASCII crop of the new f32 result around the big box
E=new(D); Eo=old(D)
y0,x0=H//2-40,W//2-60
for y in range(y0,y0+80,2):
    print(''.join('#' if Eo[y][x]>0.5 else '.' for x in range(x0,x0+120))+'   '+''.join('#' if E[y][x]>0.5 else '.' for x in range(x0,x0+120)))
