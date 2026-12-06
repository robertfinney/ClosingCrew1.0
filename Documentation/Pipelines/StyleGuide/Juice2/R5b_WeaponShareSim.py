"""R5b (LEV-105): offline replica of ItemGameTests.VisibleShare for the Down view (male body, rest pose, no armor).
Reads the rendered crew parts + parts.json and the item gear sprites + .meta pivots; pure Python (no PIL).
usage: python R5b_WeaponShareSim.py [parts dir] [items dir]   (defaults: the trunk Art folders, run from the repo root)
Calibration: on the R5 parts (be713094) it prints Box Cutter 0.198 / 9 mm 0.576, the 20 % / 58 % the PlayMode run reported."""
import zlib, struct, json, math, os, sys, re
def png(path):
    d=open(path,'rb').read(); assert d[:8]==b'\x89PNG\r\n\x1a\n',path
    i=8; idat=b''; w=h=0
    while i<len(d):
        n,=struct.unpack('>I',d[i:i+4]); t=d[i+4:i+8]; c=d[i+8:i+8+n]; i+=12+n
        if t==b'IHDR': w,h,bd,ct=struct.unpack('>IIBB',c[:10]); assert bd==8 and ct in (6,2),(path,bd,ct)
        elif t==b'IDAT': idat+=c
    bpp=4 if ct==6 else 3
    raw=zlib.decompress(idat); s=w*bpp; out=[]; prev=bytearray(s); p=0
    for y in range(h):
        f=raw[p]; line=bytearray(raw[p+1:p+1+s]); p+=1+s
        for x in range(s):
            a=line[x-bpp] if x>=bpp else 0; b=prev[x]; c=prev[x-bpp] if x>=bpp else 0
            if f==1: line[x]=(line[x]+a)&255
            elif f==2: line[x]=(line[x]+b)&255
            elif f==3: line[x]=(line[x]+((a+b)>>1))&255
            elif f==4:
                pp=a+b-c; pa=abs(pp-a); pb=abs(pp-b); pc=abs(pp-c)
                line[x]=(line[x]+(a if pa<=pb and pa<=pc else b if pb<=pc else c))&255
        out.append(bytes(line[3::4]) if bpp==4 else bytes([255])*w); prev=line
    out.reverse()  # row 0 = bottom (Unity sprite space)
    return w,h,out
class Spr:
    def __init__(s,path,px,py,ppu=400):
        s.w,s.h,s.a=png(path); s.px=px*s.w; s.py=py*s.h; s.ppu=ppu
    def alpha(s,x,y):
        x=int(math.floor(x)); y=int(math.floor(y))
        if 0<=x<s.w and 0<=y<s.h: return s.a[y][x]
        return 0
def M(tx=0,ty=0,rot=0,sx=1,sy=1):
    c=math.cos(math.radians(rot)); s=math.sin(math.radians(rot))
    return [[c*sx,-s*sy,tx],[s*sx,c*sy,ty]]
def mul(A,B):
    return [[A[0][0]*B[0][0]+A[0][1]*B[1][0],A[0][0]*B[0][1]+A[0][1]*B[1][1],A[0][0]*B[0][2]+A[0][1]*B[1][2]+A[0][2]],
            [A[1][0]*B[0][0]+A[1][1]*B[1][0],A[1][0]*B[0][1]+A[1][1]*B[1][1],A[1][0]*B[0][2]+A[1][1]*B[1][2]+A[1][2]]]
def inv(A):
    a,b,tx=A[0]; c,d,ty=A[1]; det=a*d-b*c
    return [[d/det,-b/det,(-d*tx+b*ty)/det],[-c/det,a/det,(c*tx-a*ty)/det]]
def ap(A,x,y): return (A[0][0]*x+A[0][1]*y+A[0][2],A[1][0]*x+A[1][1]*y+A[1][2])
NEW=sys.argv[1] if len(sys.argv)>1 else 'trunk/Assets/ClosingCrew/Art/Characters/Parts'
ITEMS=sys.argv[2] if len(sys.argv)>2 else 'trunk/Assets/ClosingCrew/Art/Items/Parts'
def meta_pivot(p):
    t=open(p+'.meta').read(); m=re.search(r'spritePivot: \{x: ([\d.e-]+), y: ([\d.e-]+)\}',t); return float(m.group(1)),float(m.group(2))
def load(dirp, body='male', overrides=None):
    pj=json.load(open(dirp+'/parts.json'))
    piv={s['name']:(s['pivotX'],s['pivotY']) for s in pj['sprites']}
    lay=[b for b in pj['bodies'] if b['name']==body][0]
    cache={}
    def S(n):
        if n not in cache:
            f=(overrides or {}).get(n, dirp+'/'+n+'.png')
            cache[n]=Spr(f,*piv[n])
        return cache[n]
    return lay,S
PARENT={b[0]:b[1] for b in [("Bob","Visual"),("Hips","Bob"),("Torso","Hips"),("Neck","Torso"),("Head","Neck"),("UpperArm_L","Torso"),("Forearm_L","UpperArm_L"),("Hand_L","Forearm_L"),("UpperArm_R","Torso"),("Forearm_R","UpperArm_R"),("Hand_R","Forearm_R"),("Thigh_L","Hips"),("Shin_L","Thigh_L"),("Foot_L","Shin_L"),("Thigh_R","Hips"),("Shin_R","Thigh_R"),("Foot_R","Shin_R")]}
def share(dirp, weapon, angle, body='male', hand_off=(0,0), weapon_pos=(0.005,-0.065), cover_hand=True, overrides=None, torso='torso_m', rot=None, extra_over=()):
    lay,S=load(dirp,body,overrides)
    off={b['name']:(b['x'],b['y']) for b in lay['bones']}
    rot=rot or {}
    def bone(n):
        if n=='Visual': return M()
        o=off.get(n,(0,0))
        if n=='Hand_R': o=(o[0]+hand_off[0],o[1]+hand_off[1])
        sc=1.18 if n=='Head' else 1
        return mul(bone(PARENT[n]),M(o[0],o[1],rot.get(n,0),sc,sc))
    ls=lay['limbScale']
    over=[('Hips','Hips','hips',(1,1)),('Thigh_R','Thigh_R','thigh',(1,ls)),('Shin_R','Shin_R','shin',(1,ls)),('Foot_R','Foot_R','shoe',(1,1)),
          ('Thigh_L','Thigh_L','thigh',(1,ls)),('Shin_L','Shin_L','shin',(1,ls)),('Foot_L','Foot_L','shoe',(1,1)),('Neck','Neck','neck',(1,1)),
          ('Torso','Torso',torso,(1,1)),('Head','Head','head',(1,1)),('UpperArm_L','UpperArm_L','upperarm',(1,ls)),('Forearm_L','Forearm_L','forearm',(1,ls)),
          ('Sleeve_L','UpperArm_L','sleeve',(1,1)),('Hand_L','Hand_L','hand',(1.2,1.2))]+list(extra_over)
    if cover_hand: over.append(('Hand_R','Hand_R','hand',(1.2,1.2)))
    ov=[(inv(mul(bone(b),M(0,0,0,sc[0],sc[1]))),S(sp)) for _,b,sp,sc in over]
    wpx,wpy=meta_pivot(ITEMS+'/gear_'+weapon+'.png')
    g=Spr(ITEMS+'/gear_'+weapon+'.png',wpx,wpy)
    W=mul(bone('Hand_R'),M(weapon_pos[0],weapon_pos[1],angle))
    op=sh=0
    for y in range(0,g.h,2):
        for x in range(0,g.w,2):
            if g.a[y][x]<128: continue
            op+=1
            wx,wy=ap(W,(x-g.px)/g.ppu,(y-g.py)/g.ppu)
            hid=False
            for Mi,s in ov:
                lx,ly=ap(Mi,wx,wy)
                if s.alpha(lx*s.ppu+s.px,ly*s.ppu+s.py)>=128: hid=True;break
            if not hid: sh+=1
    return sh/op
if __name__=='__main__':
    for d in [NEW]:
        for w,a in [('BoxCutter',-30),('Pistol9mm',-80)]:
            print(d.split('/')[-1], w, 'fist over weapon (R5) %.3f'%share(d,w,a), 'weapon over far fist (R5b) %.3f'%share(d,w,a,cover_hand=False))
