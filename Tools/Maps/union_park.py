"""Survey-fitted palm courts, raised granite seating and terraced planting beds."""
import random,math
from union_trees import tree,palm
from union_detail import shade

def build(g):
    cuts=[]
    rng=random.Random(771)
    def garden(x0,x1,y0,y1,z,trees,palms=False,stone=False):
        x,y,w,d=(x0+x1)/2,(y0+y1)/2,x1-x0,y1-y0
        # Clip to just below new paving. A full-depth skirt meets the
        # underlying garage and retaining walls at different elevations.
        cuts.append((x0,x1,y0,y1,z-.32,17.5))
        g.box(x,y,z-2.53,w+.04,d+.04,5,0x918878)
        nx,ny=round(w/1.25),round(d/1.25)
        dx,dy=w/nx,d/ny
        for i in range(nx):
            for j in range(ny):
                u,v=x0+dx*(i+.5),y0+dy*(j+.5)
                col=0xbbb09f if stone or palms else 0x65733e
                # Soft contact below the canopies, with a common sun direction.
                dist=min(((u-tx+1.1)**2+(v-ty-1.65)**2)/h**2 for tx,ty,h in trees)
                tint=rng.uniform(.96,1.035)*(1-.30*math.exp(-dist*12))
                g.box(u,v,z-.06,dx-.012,dy-.012,.12,shade(col,tint))
        if not palms:
            for s in (-1,1):
                g.box(x,y+s*(d/2-.13),z+.105,w,.26,.21,0x938878)
                g.box(x,y+s*(d/2-.13),z+.235,w+.04,.31,.06,0xd1c5b3)
                g.box(x+s*(w/2-.13),y,z+.105,.26,d-.52,.21,0xb2aa9b)
            if not stone:
                for _ in range(round(w*d*4)):
                    u,v=rng.uniform(x0+.32,x1-.32),rng.uniform(y0+.32,y1-.32)
                    a=rng.random()*math.tau
                    g.tri((u-.10,v,z),(u+.1,v,z),(u+math.cos(a)*.13,v+math.sin(a)*.11,z+rng.uniform(.08,.33)),
                          rng.choice((0x87944b,0x647739,0x939748,0x475734)))
        for tx,ty,h in trees:
            def disk(r,a,b,c):
                g.tube((tx,ty,z+a),(tx,ty,z+b),r,r,c,24)
            r=1.34 if palms else .82
            disk(r+.22,0,.06,0x706654)
            disk(r+.13,.06,.15,0xc1b7a5)
            disk(r,.15,.166,0x514232)
            (palm if palms else tree)(g,tx,ty,z+.16,h,rng.randint(1,99999))
    # Orthophoto palm centers measured separately at the four corners.
    garden(-60,-37.58,17.4,26.3,1.75,[(-56,22,10.7),(-48,22,11.1)],True)
    garden(-46.5,-36.5,26.3,35.1,2.11,[(-42,29.1,11.4)],True)
    garden(36.35,48.5,27.5,41.2,2.31,[(42.4,28.3,12.2),(42.9,36.8,11.3)],True)
    garden(37.15,62,17.35,27.5,2.43,[(49.8,21.7,11.5),(57.4,21.4,10.8)],True)
    garden(-62,-37.5,-24.45,-16.48,1.16,[(-57.2,-21.4,12.4),(-48.2,-21.5,12.6)],True)
    garden(-46.95,-37.65,-40.25,-24.45,.99,[(-42.3,-28.2,12.5),(-42.3,-36.5,11.5)],True)
    garden(37.01,62,-24.3,-16.14,2.57,[(50.1,-21.2,11.9),(57.4,-21.6,12.1)],True)
    garden(38,47.65,-41.3,-24.3,2.51,[(42.9,-28.3,12),(42.5,-36.9,11.7)],True)
    # Rows of flowering trees and the two clipped lawns on Post Street.
    garden(-14.9,-5.22,25.2,35.88,2.8,[(-10.1,30,6.7)],stone=True)
    garden(5.44,14.63,25.2,35.8,2.97,[(9.8,30.1,6.6)],stone=True)
    garden(-37.58,-5.88,17.74,23.3,2.51,[(x,20.4,5.7+.33*(i%3)) for i,x in enumerate((-34,-28,-22,-16,-10))])
    garden(6,37.15,17.74,23.24,3.32,[(x,20.5,5.7+.41*(i%3)) for i,x in enumerate((10,16,22,28,34))])
    garden(-37.5,-4.63,-21.5,-15.53,2.12,[(x,-18.6,4.27+.3*(i%2)) for i,x in enumerate((-34,-28,-22,-16,-10))])
    garden(4.72,37,-21.5,-15.53,3.21,[(x,-18.4,4.14+.38*(i%2)) for i,x in enumerate((10,16,22,28,34))])
    for i,x in enumerate((-35.8,-25.55,-15.6)):
        for y in (-34.45,-27.47):
            garden(x-4.17,x+4.17,y-2.84,y+2.84,1.12+i*.14,[(x,y,5.32+.47*(i%2))])
    for x,y,z in [(-58.32,12,1.48),(-57.95,-11.54,1.31),(56.87,11.3,2.34),(56.61,-10.33,2.66)]:
        garden(x-3.07,x+3.07,y-5.7,y+5.7,z,[(x,y-2.8,5.25),(x,y+2.8,6.03)])
    # Clear the malformed pole tops left around the outer curb and bridge
    # the little gaps in the old canopy at the stepped paving transitions.
    for x,y,r in [(-61,0,1.45),(61,0,1.5)]:
        cuts.append((x-r,x+r,-41.8,41.8,3.6,18))
    cuts.extend([(-62,62,39.45,42.2,4.5,18),(-62,62,-42.2,-39.7,4.7,18),
                 (-48,-37.45,-26,-24.43,4,17),(37.5,49,-26,-24.28,4,17),
                 (36.5,50,15.6,27.6,7.65,17),(-47,-36,15.5,26.4,6.7,17)])
    # Replace the distorted fixtures with a pair of slender plaza light rows.
    for y in (-24.96,25.12):
        for x in (-30,-21,-12,11,20,29):
            cuts.append((x-1.32,x+1.32,y-1.42,y+1.42,3.63,14))
            z=6.68+.015*x
            g.tube((x,y,-.25),(x,y,z),.092,.053,0x474d51,8)
            g.tube((x,y,z-.22),(x,y,z),.094,.235,0x63645e,12)
            g.tube((x,y,z),(x,y,z+.16),.235,.165,0xefeacc,12)
            g.tube((x,y,z+.16),(x,y,z+.21),.19,.08,0x434949,12)
    # Reface the two north lawns and low stairs adjoining the palm court.
    for a,b,h in [(-36.5,-18.1,2.41),(18.25,36.35,2.85)]:
        x=(a+b)/2
        cuts.append((a,b,25.86,38.53,h-.28,15))
        g.box(x,32.195,h-1.51,b-a,12.67,3,0x9f9485)
        for i in range(12):
            y=25.86+(i+.5)*12.67/12
            g.box(x,y,h-.044,b-a,12.67/12,.088,0x627438 if i%2 else 0x66773b)
        for y in (26.02,38.39):
            g.box(x,y,h+.036,b-a,.32,.15,0xbfb49e)
    for i in range(8):
        x=48.5+i*1.69
        h=2.29-.19*i
        cuts.append((x,x+1.69,27.5,41.2,h-.2,17))
        g.box(x+.845,34.35,h-2,1.69,13.7,4,0xb7aa95)
        g.box(x+1.63,34.35,h,.12,13.7,.04,0xd2c8b3)
    return cuts
