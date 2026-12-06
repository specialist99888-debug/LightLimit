"""Bake the original observatory material atlas. Run from the project root."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

out = Path("Assets/LightLimit/Presentation/Resources/Observatory")
out.mkdir(parents=True, exist_ok=True)
size = 512
rng = np.random.default_rng(81452)
y, x = np.mgrid[0:size, 0:size] / (size - 1) * 2 - 1
y = -y
r = np.hypot(x, y)
angle = np.arctan2(y, x)
clip = lambda a: np.clip(a, 0, 1)
def noise(freq):
    values = (rng.random((freq, freq)) * 255).astype("uint8")
    return np.asarray(Image.fromarray(values).resize((size, size), Image.Resampling.BICUBIC)) / 255.
n = sum(noise(k)*a for k,a in [(6,.32),(12,.25),(29,.18),(65,.13),(130,.08),(332,.04)])
fine = noise(185)
def colors(v, stops):
    return np.stack([np.interp(v, np.linspace(0,1,len(stops)), np.asarray(stops)[:,i]) for i in range(3)],axis=-1)
def tile(rgb, alpha):
    return Image.fromarray(np.dstack((np.clip(rgb,0,255),clip(alpha)*255)).astype("uint8"))
atlas = Image.new("RGBA",(4*size,2*size))
def put(i, rgb, a):
    atlas.paste(tile(rgb,a),((i%4)*size,(i//4)*size))
# Twisted streams of condensed dust with gaps and a dense warm centre.
rr = np.hypot(x, y*1.35)
phase = np.arctan2(y*1.35,x) + rr*5 + (n-.5)*2.8
arms = (.5+.5*np.cos(phase*3))**2
density = clip((n-.30)*2.7)*(.29+.71*arms)*np.exp(-rr**2*2.7)
density *= clip((1-rr)*5)
put(0,colors(clip(n*.8+arms*.28+np.exp(-rr*5)*.8),[(26,43,78),(68,86,132),(181,137,156),(255,202,152),(255,240,201)]),clip(density*1.85))
# Directional lighting, procedural relief and raised crater rims on a spheroid.
body=.82
z=np.sqrt(clip(1-(r/body)**2))
terrain=n.copy()
for i in range(135):
    cx,cy=rng.uniform(-.88,.88,2)
    radius=rng.uniform(.012,.115)**1.05
    d=np.hypot(x-cx,y-cy)/radius
    terrain += rng.uniform(.035,.10)*np.exp(-((d-1)/.19)**2)-rng.uniform(.04,.11)*np.exp(-d**4*1.7)
dy,dx=np.gradient(terrain)
light=clip(-.71*x/body+.52*y/body+.38*z)
relief=np.clip((dx+dy)*3.4,-.4,.4)
put(1,colors(clip(.09+.65*light+(terrain-.45)*.7+relief+.09*(1-z)),[(19,21,40),(51,45,68),(105,73,80),(175,111,85),(230,171,120),(255,224,182)]),clip((body-r)*size))
# Latitude bands warped by atmospheric shear around the terminator.
lat=(y+.19*x)/body
bands=.5+.5*np.sin(lat*46+n*11+.55*np.sin(x*9+lat*16))
v=clip(.12+light*.61+.09*bands+.15*n+.10*(1-z))
put(2,colors(v,[(17,27,51),(30,52,81),(54,92,115),(111,161,167),(195,207,181),(255,223,174)]),clip((body-r)*size))
# Granulated photospheres, corona and prominences.
for i,stops in [(3,[(89,33,48),(190,66,33),(252,137,57),(255,212,111),(255,244,198)]),(4,[(45,36,93),(87,75,169),(147,139,235),(196,214,255),(242,252,255)])]:
    sphere=.56
    limb=np.sqrt(clip(1-(r/sphere)**2))
    texture=np.sin(n*37+angle*2+r*6)*.07+fine*.12
    value=clip(.24+limb*.48+(n-.4)*.52+texture)
    flare=np.exp(-np.maximum(r-sphere,0)*15)*(.32+.68*n)*(.7+.3*np.sin(angle*14+n*18))
    put(i,colors(np.where(r<sphere,value,.4+n*.4),stops),np.maximum(clip((sphere-r)*size),flare)*clip((1-r)*8))
# Dust-banded tilted ring in its own plane, suitable for rear/front half quads.
bands=.6+.25*np.sin(r*180+n*2)+.16*np.sin(r*440)
gap=1-.9*np.exp(-((r-.78)/.014)**2)
put(5,colors(clip(.15+.65*(1-r)+.4*bands+.22*n),[(69,49,73),(123,85,101),(185,139,121),(240,199,153),(255,231,189)]),clip((r-.50)*19)*clip((.99-r)*22)*bands*gap)
# Feathered emission with optically thin wisps for the surrounding field.
v=clip((n-.31)*2.4)*np.exp(-((y-.24*np.sin(3*x)-.18*x)*2.5)**2)
put(6,colors(clip(n*1.2+.22*x),[(24,32,63),(52,56,95),(93,78,115),(138,102,120),(165,133,145)]),v*clip((1-r)*2)*.82)
put(7,np.full((size,size,3),255),np.ones_like(r))
atlas.save(out/"Celestial.png")
# An embossed, rounded nine-slice interface surface.
s=128
yy,xx=np.mgrid[:s,:s]
panel=np.zeros((s,s,4),dtype=np.uint8)
for yy0 in range(s):
    panel[yy0,:,:3]=int(255-yy0*.27)
panel[:,:,3]=255
skin=Image.fromarray(panel)
mask=Image.new("L",(s,s)); ImageDraw.Draw(mask).rounded_rectangle((0,0,s-1,s-1),radius=18,fill=255)
skin.putalpha(mask)
draw=ImageDraw.Draw(skin)
draw.rounded_rectangle((1,1,s-2,s-2),radius=17,outline=(255,255,255,215),width=2)
skin.save(out/"Surface.png")
# Engraved instrument emblems. Coordinates are in a 96-unit drawing space.
import math
emblems=Image.new("RGBA",(512,256))
gold=(254,204,147,255); silver=(199,198,235,255); shade=(77,82,111,255)
for index in range(8):
    art=Image.new("RGBA",(384,384)); d=ImageDraw.Draw(art)
    def line(points,color=gold,width=2):
        d.line([(int(x*4),int(y*4)) for x,y in points],fill=color,width=int(width*4),joint="curve")
    def ring(cx,cy,rx,ry,color=gold,width=2):
        d.ellipse(tuple(int(k*4) for k in (cx-rx,cy-ry,cx+rx,cy+ry)),outline=color,width=int(width*4))
    def dot(cx,cy,r,color):
        d.ellipse(tuple(int(k*4) for k in (cx-r,cy-r,cx+r,cy+r)),fill=color)
    def polar(a,r):
        return (48+r*math.cos(a),48+r*math.sin(a))
    ring(48,48,41,41,shade,1)
    if index==0:
        ring(48,48,28,28);ring(48,48,15,15,silver,1)
        for j in range(6):
            a=j*math.pi/3; line([polar(a,27),polar(a+.5,16),polar(a+1.5,16)])
    elif index==1:
        for j in range(3):
            a=j*2*math.pi/3;line([polar(a-.53,33),polar(a,19),polar(a+.53,33)],silver,3)
            line([polar(a,19),polar(a,10)])
        ring(48,48,10,10);dot(48,48,4,gold)
    elif index==2:
        line([(14,57),(33,46),(42,49),(55,40),(66,44),(82,36)],silver,4)
        for x0,y0 in [(28,50),(68,41)]:
            line([(x0-12,y0-7),(x0-2,y0-12),(x0+9,y0+5),(x0-1,y0+10),(x0-12,y0-7)])
        ring(48,47,9,9)
    elif index==3:
        pts=[polar(j*math.pi/3,29) for j in range(6)]
        line(pts+[pts[0]],silver,2)
        for pt in pts:line([pt,(48,48)],shade);dot(*pt,3,gold)
        ring(48,48,11,11)
    elif index==4:
        line([(17,39),(62,67),(77,45),(33,23),(17,39)],silver,3)
        for j in range(1,5):line([(17+j*9,39+j*5.6),(33+j*8.8,23+j*4.4)],gold,1.3)
        line([(46,57),(41,73),(60,73)])
    elif index==5:
        ring(48,47,19,19,silver);ring(48,47,27,27,shade)
        line([(48,13),(48,31),(61,48),(48,64),(48,82)],gold,3)
        dot(48,47,6,gold)
    else:
        for j in range(3):
            yy=32+j*13;line([(21,yy+7),(48,yy-6),(75,yy+7)],gold if j==0 else silver,3)
    emblems.paste(art.resize((128,128),Image.Resampling.LANCZOS),((index%4)*128,(index//4)*128))
emblems.save(out/"Instruments.png")
