"""Rebuild the two café seating clusters in the local Union Square study.

build(g) adds meshes and returns the exact axis-aligned boxes to remove from
the source mesh. Coordinates are metres east, north and up.
"""
from pathlib import Path
import math
import random

import numpy as np


ROOT = Path(__file__).resolve().parents[2]
TAU = math.tau
# Canopy centers, arranged in two staggered clusters.
CENTERS = [
    (-19.37,7.20,False),(-15.80,5.84,False),(-11.12,5.25,False),
    (-20.51,-.32,False),(-15.78,-.18,False),(-11.12,-.05,True),
    (-20.41,-5.89,False),(-16.01,-6.10,False),(-11.18,-6.01,False),
    (12.24,5.58,False),(16.12,5.69,False),(20.58,5.58,False),
    (10.75,-.10,True),(15.91,-.28,False),(20.68,-.18,False),
    (10.79,-5.71,False),(16.13,-5.75,False),(20.51,-5.82,False),
]


def pixel(x, y):
    return int((x+90)*8), int((70-y)*8)


def ground_plane(heights, x, y):
    # Fit the low surface in an annulus outside the old canopy. Neighbouring
    # canopies and invalid samples are excluded before robust regression.
    samples = []
    for dx in np.arange(-2.8, 2.81, .2):
        for dy in np.arange(-2.8, 2.81, .2):
            r = math.hypot(dx, dy)
            xx, yy = x+dx, y+dy
            if not 1.85 <= r <= 2.8:
                continue
            if any((xx-a)**2+(yy-b)**2 < 1.85**2 for a,b,_ in CENTERS):
                continue
            u,v = pixel(xx,yy)
            z = float(heights[v,u])
            if -20 < z < 20 and math.isfinite(z):
                samples.append((dx,dy,z))
    if len(samples) < 20:
        raise ValueError("Insufficient pavement samples")
    s = np.array(samples)
    mat = np.column_stack((np.ones(len(s)),s[:,:2]))
    val = s[:,2]
    beta = np.linalg.lstsq(mat, val, rcond=None)[0]
    for _ in range(5):
        resid = val-mat@beta
        # Favor the pavement over elevated fragments and canopy shadows.
        scale = max(.035, float(np.median(np.abs(resid)))*1.7)
        weight = np.minimum(1, scale/np.maximum(np.abs(resid), 1e-8))**2
        weight[resid > .55] *= .05
        beta = np.linalg.lstsq(mat*weight[:,None]**.5, val*weight**.5, rcond=None)[0]
    return beta


def shade(c, s):
    return tuple(max(0,min(255,round(q*s))) for q in c)


def point(x,y,z,r,a):
    return (x+r*math.cos(a),y+r*math.sin(a),z)


def disc(g,x,y,z,r,c,n=16):
    for i in range(n):
        a,b=TAU*i/n,TAU*(i+1)/n
        g.tri((x,y,z),point(x,y,z,r,a),point(x,y,z,r,b),c)


def ring(g,x,y,z,r,thick,c,n=16):
    for i in range(n):
        a,b=TAU*i/n,TAU*(i+1)/n
        g.quad(point(x,y,z,r,a),point(x,y,z,r,b),
               point(x,y,z,r-thick,b),point(x,y,z,r-thick,a),c)


def build(g):
    with np.load(Path('pavement.npz')) as pavement:
        heights,image=pavement['z'],pavement['rgb']
    cuts = []
    metal=(62,70,68)
    steel=(113,120,113)
    timber=(151,105,66)
    pale=(185,166,135)
    for index,(x,y,orange) in enumerate(CENTERS):
        rng=random.Random(620+index)
        base, sx, sy = ground_plane(heights,x,y)
        sx, sy = float(np.clip(sx,-.06,.06)),float(np.clip(sy,-.06,.06))
        z=float(base)+.025
        def floor(xx,yy):
            return z+sx*(xx-x)+sy*(yy-y)
        # Full replacement patch includes the old canopy and its NW shadow.
        xmin,xmax,ymin,ymax=x-1.72,x+1.72,y-1.60,y+2.15
        cuts.append((xmin,xmax,ymin,ymax,z-.42,z+4.6))
        nx,ny=14,15
        for j in range(ny):
            ya,yb=ymin+(ymax-ymin)*j/ny,ymin+(ymax-ymin)*(j+1)/ny
            # The clear paving bands run east-west. Sample a clean nearby
            # section at the same northing to retain the stone color changes.
            u0,v=pixel(-29,(ya+yb)/2)
            rgb=np.median(image[v,max(0,u0-12):u0+12],axis=0)
            col=tuple(int(q) for q in rgb)
            for i in range(nx):
                xa,xb=xmin+(xmax-xmin)*i/nx,xmin+(xmax-xmin)*(i+1)/nx
                col1=shade(col,rng.uniform(.98,1.02))
                g.quad((xa,ya,floor(xa,ya)),(xb,ya,floor(xb,ya)),
                       (xb,yb,floor(xb,yb)),(xa,yb,floor(xa,yb)),col1)
        # A shallow skirt prevents pinholes where the scanned ground meets
        # the replacement. It is buried below the local pavement.
        corners=[(xmin,ymin),(xmax,ymin),(xmax,ymax),(xmin,ymax)]
        for (ax,ay),(bx,by) in zip(corners,corners[1:]+corners[:1]):
            g.quad((ax,ay,floor(ax,ay)-.50),(bx,by,floor(bx,by)-.50),
                   (bx,by,floor(bx,by)),(ax,ay,floor(ax,ay)),(134,132,122))
        # Heavy circular foot, pole and runner.
        g.tube((x,y,z),(x,y,z+.055),.25,.25,metal,16)
        g.tube((x,y,z+.055),(x,y,z+.12),.25,.11,steel,16)
        g.tube((x,y,z+.11),(x,y,z+2.83),.035,.028,metal,10)
        g.tube((x,y,z+1.73),(x,y,z+1.86),.055,.055,steel,10)
        # Eight sewn panels. Each is curved in section and gently scalloped
        # between ribs, with a short hanging valance.
        colors = ((211,156,70),(229,176,86)) if orange else ((65,105,171),(81,125,192))
        radius=1.18*rng.uniform(.96,1.04)
        rotation=rng.uniform(0,TAU)
        def canopy(rad,a,scallop=0):
            zz=z+2.84-.39*(rad/radius)**1.55-scallop
            return point(x,y,zz,rad,a)
        for panel in range(8):
            a=rotation+TAU*panel/8
            b=rotation+TAU*(panel+1)/8
            col=colors[panel%2]
            for section in range(3):
                ra,rb=radius*section/3,radius*(section+1)/3
                for side in range(2):
                    aa=a+(b-a)*side/2
                    bb=a+(b-a)*(side+1)/2
                    sa=.035*(ra/radius)**2 if side==1 else 0
                    sb=.035*(rb/radius)**2 if side==0 else 0
                    # Mid-panel dips below the rib.
                    p0=canopy(ra,aa,sa)
                    p1=canopy(rb,aa,.035*(rb/radius)**2 if side==1 else 0)
                    p2=canopy(rb,bb,.035*(rb/radius)**2 if side==0 else 0)
                    p3=canopy(ra,bb,.035*(ra/radius)**2 if side==0 else 0)
                    g.quad(p0,p1,p2,p3,shade(col,1-.035*section))
            for side in range(2):
                aa=a+(b-a)*side/2;bb=a+(b-a)*(side+1)/2
                p=canopy(radius,aa,.035 if side else 0)
                q=canopy(radius,bb,.035 if side==0 else 0)
                g.quad(p,q,(q[0],q[1],q[2]-.11),(p[0],p[1],p[2]-.11),shade(col,.82))
            last=canopy(0,a)
            for k in range(1,4):
                end=canopy(radius*k/3,a)
                g.tube((last[0],last[1],last[2]-.027),
                       (end[0],end[1],end[2]-.027),.012,.012,steel,5)
                last=end
            anchor=canopy(radius*.55,a)
            g.tube((x,y,z+1.80),(anchor[0],anchor[1],anchor[2]-.035),
                   .012,.012,metal,5)
        g.tube((x,y,z+2.82),(x,y,z+2.96),.056,.028,steel,8)
        # Slatted round café table around the umbrella shaft.
        g.tube((x,y,z+.10),(x,y,z+.72),.07,.055,metal,10)
        for i in range(4):
            a=rotation+TAU*i/4
            foot=point(x,y,z+.035,.33,a)
            g.tube((x,y,z+.20),foot,.032,.027,metal,6)
        g.tube((x,y,z+.71),(x,y,z+.755),.43,.43,metal,20)
        disc(g,x,y,z+.759,.425,pale,20)
        for i in range(-3,4):
            yy=y+i*.10
            span=math.sqrt(max(0,.415**2-(i*.10)**2))
            g.box(x,yy,z+.776,span*2,.084,.027,timber)
        # Four individual bistro chairs, turned toward the table.
        for chair in range(4):
            a=rotation+TAU*(chair+.15)/4
            d=(math.cos(a),math.sin(a))
            t=(-d[1],d[0])
            cx,cy=x+d[0]*.86,y+d[1]*.86
            cz=floor(cx,cy)
            def pos(u,v,h):
                return (cx+d[0]*u+t[0]*v,cy+d[1]*u+t[1]*v,cz+h)
            for u in (-.18,.18):
                for v in (-.18,.18):
                    g.tube(pos(u*1.20,v*1.20,.015),pos(u,v,.44),.019,.019,metal,6)
            for k in range(4):
                v=(k-1.5)*.10
                g.quad(pos(-.22,v-.042,.46),pos(.22,v-.042,.46),
                       pos(.22,v+.042,.46),pos(-.22,v+.042,.46),shade(timber,1+.025*k))
            for v in (-.20,.20):
                g.tube(pos(.19,v,.42),pos(.25,v,.91),.021,.019,metal,6)
            for hh in (.68,.80,.91):
                g.tube(pos(.25,-.20,hh),pos(.25,.20,hh),.025,.025,timber,6)
    return cuts
