"""Bake nine aligned transparent station modules in a common isometric projection."""
from pathlib import Path
import math
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1] / "Assets/LightLimit/Presentation/Resources/Shipyard"
OUT.mkdir(exist_ok=True)
S = 2
W, H = 400, 180
steel = "#9ca9bf"
dark = "#414b65"
rim = "#d5d9de"
gold = "#e3ae72"
ice = "#99e4ed"
violet = "#968fbf"

def point(v):
    x, y, z = v
    return ((W / 2 + (x - y) * 1.08) * S, (H * .53 + (x + y) * .32 - z * .91) * S)

def face(*vs, fill, edge=dark):
    pts = list(map(point, vs))
    draw.polygon(pts, fill=fill)
    if edge:
        draw.line(pts + pts[:1], fill=edge, width=S)

def line(a, b, color=rim, width=1):
    draw.line([point(a), point(b)], fill=color, width=width*S)

def block(x,y,z,dx,dy,dz,top=steel,side=dark,front="#65718a"):
    a,b,c,d=(x,y,z+dz),(x+dx,y,z+dz),(x+dx,y+dy,z+dz),(x,y+dy,z+dz)
    face(b,(b[0],b[1],z),(c[0],c[1],z),c,fill=side)
    face(d,(d[0],d[1],z),(c[0],c[1],z),c,fill=front)
    face(a,b,c,d,fill=top)

def truss(a,b,y=0,z=0):
    for dy,dz in [(-4,0),(4,0),(0,7)]:
        line((a,y+dy,z+dz),(b,y+dy,z+dz),steel,2)
    for x in range(a,b-7,8):
        line((x,y+4,z),(x+8,y,z+7),gold)
        line((x,y,z+7),(x+8,y+4,z),rim)

def panel(x,y,length):
    block(x,y,5,length,23,2,"#626495","#363650","#4c506f")
    for j in range(0,length,8):
        line((x+j,y,7),(x+j,y+23,7),"#adb3d7")
    for j in [7,15]:
        line((x,y+j,7),(x+length,y+j,7),"#848ab6")

def ring(x,y,z,r,inner):
    for i in sorted(range(28), key=lambda n: sum((math.cos(n*math.tau/28),math.sin(n*math.tau/28)))):
        a,b=i*math.tau/28,(i+1)*math.tau/28
        def v(rad, ang, h):
            return (x+rad*math.cos(ang), y+rad*math.sin(ang), z+h)
        face(v(r,a,0),v(r,b,0),v(r,b,5),v(r,a,5),fill=dark)
        face(v(inner,a,5),v(r,a,5),v(r,b,5),v(inner,b,5),fill=gold if i%7==0 else steel)
        if i%4==0:
            line(v(r,a,3),v(r,b,3),ice,2)

def build(part):
    if part==0:
        truss(-44,38)
        block(-12,-12,-6,25,24,16,rim)
        for x in [-9,0,9]:
            block(x,12,-2,4,2,4,ice)
    if part==1:
        ring(0,0,1,39,30)
        for a in range(0,360,90):
            t=math.radians(a)
            line((0,0,4),(30*math.cos(t),30*math.sin(t),5),rim,3)
    if part==2:
        block(-9,-8,11,18,16,12,gold)
        line((0,0,20),(0,0,48),rim,3)
        ring(0,0,34,11,8)
        block(-2,-2,45,4,4,5,ice)
    if part==3:
        truss(-131,-40)
        block(-133,-5,-3,15,12,12,rim)
    if part==4:
        for x in [-124,-91]:
            panel(x,-40,29)
            line((x+14,-17,5),(x+14,0,4),gold,2)
    if part==5:
        for x in [-124,-91]:
            line((x+14,0,4),(x+14,17,5),gold,2)
            panel(x,17,29)
    if part==6:
        truss(38,107)
        block(90,-12,-2,32,24,12,rim)
        for y in [-10,7]:
            block(117,y,0,33,4,5,gold)
    if part==7:
        for y in [-9,4]:
            block(70,y,3,14,7,10,violet)
        block(102,-8,11,9,16,14,gold)
        line((105,0,25),(143,0,33),rim,2)
        line((143,0,33),(143,0,12),gold)
    if part==8:
        face((117,-5,9),(134,-12,7),(151,0,9),(134,11,7),(117,5,9),fill=steel)
        face((119,-3,12),(131,-5,15),(151,0,9),(131,5,12),fill=rim)
        line((120,-3,10),(118,-2,10),ice,3)
        block(95,12,2,10,3,3,ice)

for part in range(9):
    img = Image.new("RGBA",(W*S,H*S))
    draw = ImageDraw.Draw(img)
    build(part)
    img.resize((W,H),Image.Resampling.LANCZOS).save(OUT / f"Module{part}.png")

