"""Repeatable HDRP Lit detail data. Run with Python, Pillow and numpy.
Usage: python weave.py Path/To/Assets/Patina/Surfaces/Maps
R = albedo delta, G = normal Y, B = smoothness delta, A = normal X.
"""
from pathlib import Path
import sys
import numpy as np
from PIL import Image

out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(1978)

def grid(size):
    global n, x, y
    n = size
    y, x = np.indices((size, size), dtype='f') / size

def noise(w, h=None):
    # Periodic interpolation, including opposite edges.
    h = h or w
    g = rng.standard_normal((h,w), dtype='f')
    def axis(t, span):
        t = t * span
        p = np.floor(t).astype(int)
        v = t-p
        return p%span, (p+1)%span, (v*v*(3-2*v)).astype('f')
    a,b,u = axis(x,w)
    c,d,v = axis(y,h)
    return (g[c,a]*(1-u)+g[c,b]*u)*(1-v)+(g[d,a]*(1-u)+g[d,b]*u)*v

def fb(m):
    return noise(m)*.67 + noise(2*m)*.4 + noise(4*m)*.26 + noise(8*m)*.16 + noise(16*m)*.11

def band(a):
    return np.cos(np.pi*2*a)

def save(name, color, height, shine, relief=1):
    dx = (np.roll(height,1,1)-np.roll(height,-1,1))*relief
    dy = (np.roll(height,-1,0)-np.roll(height,1,0))*relief
    inv = 1/np.sqrt(1+dx*dx+dy*dy)
    data = np.stack([color,dy*inv,shine,dx*inv],axis=-1)
    data = np.rint(np.clip((data+1)*127.5,0,255)).astype(np.uint8)
    Image.fromarray(data).save(out/(name+".png"),compress_level=2)

def scores(count,length):
    field = np.zeros((n,n),dtype='f')
    for _ in range(count):
        cx,cy = rng.uniform(0,n,2)
        angle = rng.normal(0,.19) if rng.random()<.72 else rng.uniform(-2,2)
        c,s = np.cos(angle),np.sin(angle)
        k = int(rng.uniform(.14,1)**2*length*n)+3
        width = rng.uniform(.45,1.32)
        px = np.arange(-k,k+1)
        py = np.arange(-4,5)[:,None]
        dx = px*c
        row = px*s
        q = np.exp(-((py+np.rint(row)-row)/width)**2)*np.maximum(0,1-(px/k)**2)
        np.maximum.at(field,((int(cy)+np.rint(row).astype(int)+py)%n,
                      (int(cx)+np.rint(dx).astype(int))%n),q*rng.uniform(.34,1))
    return field

grid(1024)
dust = fb(6)
grain = noise(15,453)*.19 + noise(5,167)*.21 + noise(4,40)*.14
grain += .1*band(210*y+noise(4,22)*1.7+.3*band(2*x+19*y))
cut = scores(520,.074)
pore = np.maximum(0,noise(73,802)-1.22)*.37
wear = np.clip(fb(11)-.35,0,1)
save("Shellac", .045*dust+.22*grain+.56*cut-.39*pore+.13*wear,
     grain*.16-.27*cut-.3*pore+.011*noise(800),
     .3*dust-.9*cut-.38*wear+.26*grain-.55*pore)
metal = fb(7)
oxide = np.clip((metal+noise(290)*.22-.13)*1.5,0,1)
hair = scores(970,.057)
save("Etched", -.52*oxide+.11*noise(41)+.36*hair,
     noise(30,738)*.053+noise(925)*.022-oxide*.083-.21*hair,
     -.65*oxide+.21*noise(99)-.58*hair+.12)
fine = noise(260)
dimple = np.tanh(fine*1.5)
save("Morocco", dimple*.16+fb(8)*.14+.25*cut,
     dimple*.125 + noise(960)*.036-.11*cut,
     dimple*.32-.26*fb(8)-.42*cut)

# Small offset yarns and broad patterns live in one mipmapped sample.
for name,count,pattern in (("Flax",134,0),("Merino",160,1),("Damask",184,2)):
    warp=x*count+noise(22,13)*.13
    weft=y*count+noise(13,31)*.12
    weave=band(.5*warp)*band(.5*weft)
    yarn=band(warp)*(.5+.32*weave)+band(weft)*(.5-.32*weave)
    fuzz=noise(950)
    slub=noise(180,5)*.5+noise(9,210)*.35
    if pattern==0:
        motif=.06*band(x*32+y*32)*band(x*32-y*32)+noise(16)*.05
    if pattern==1:
        twill=abs((x*7)%1-.5)
        motif=.12*band(twill*6+y*24)+.048*band(twill*12+y*48)+noise(14)*.047
    if pattern==2:
        # Staggered damask medallions, mirrored fronds and stitched border.
        a = np.abs((x*4+.5)%1-.5)*2
        b = ((y*3+.5)%1-.5)*2
        def leaf(u,v,w,h,bend=0):
            z = (b-v)/h
            return np.clip(5*(1-((a-u-bend*z)/w)**2-z*z),0,1)
        emblem = np.maximum.reduce([leaf(0,-.27,.079,.33),
            leaf(.185,-.084,.072,.221,-.088),leaf(.278,.196,.07,.21,-.148),
            leaf(0,.244,.036,.235), leaf(.133,.328,.047,.15,-.072)])
        line = a+.508-.56*band(b*.5)
        frame = np.exp(-((line-.91)/.028)**2)+.54*np.exp(-((line-.99)/.018)**2)
        motif=.166*emblem+.115*frame-.025+.029*band(16*x)
    save(name,.29*yarn+.10*slub+.14*fuzz+motif,
         .175*yarn+.065*fuzz+.19*motif+.026*slub, .37*weave+.22*fuzz+motif*1.3)

# Non-tiling UV0 on the floor and each wall face. Darken seams, not the whole room.
def edge(z):
    return np.minimum(z,1-z)
def contact(z,radius):
    return np.exp(-z/radius)
blemish=fb(9)
dirt=np.clip(.58+blemish*.28+noise(210)*.09,.15,1)
damp=contact(edge(y),.078)+contact(edge(x),.033)
drips=noise(490,14)
stain=np.clip(damp*(dirt*.87+.18*drips)+np.maximum(0,blemish-.66)*.23,0,1)
save("Sizing",-.87*stain+.052*noise(740)+.06*blemish,
     noise(840)*.049+noise(122)*.041+.097*stain,-.51*stain+.19*blemish)
grid(2048)
grime=fb(12)
border=contact(np.minimum(edge(y),edge(x)),.058)
scrapes=scores(2400,.022)
tread=np.clip(1-border*1.65,0,1)
age=np.clip(border*(.82+grime*.22)+.10*grime,0,1)
save("Footfall", .115*grime-.72*age+scrapes*.49,
     .022*noise(1900)-scrapes*.233+.055*noise(133),
     -.82*age-.84*scrapes+grime*.21+tread*.17)
