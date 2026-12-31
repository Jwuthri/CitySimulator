"""Powell Street elevations, in the rectified survey's top-down pixels.

The two light courts have street-level entrances and recessed upper walls.
Window openings, sills and projecting hoods are separate from the photograph.
"""
import math
import numpy as np
from post.survey import Front


class Elevation:
    def __init__(self,g,pixels,name,lo,hi,plane,z0,z1):
        self.g=g
        self.name=name
        self.plane=plane
        self.wall=Front(g,pixels,'W',lo,hi,plane,z0,z1)
        self.w,self.h=self.wall.w,self.wall.h

    def box(self,u,v,depth,w,h,thickness,color):
        f=self.wall
        # The front's horizontal coordinate follows increasing local y.
        self.g.box(-self.plane-depth,f.x(u),f.z(v),
                   thickness,abs(f.dx*w),abs(f.dz*h),color)

    def window(self,l,t,r,b):
        f=self.wall
        f.part(l,t,r,b,.23,back=0)
        mid=(l+r)/2
        stone=0xb0a390
        sash=0x55504a
        for u in (l,r):
            self.box(u,(t+b)/2,.105,1.7,b-t,.24,stone)
        self.box(mid,b,.035,r-l+5,3.4,.42,stone)
        self.box(mid,t+1,.14,r-l,2.0,.15,sash)
        self.box(mid,t+(b-t)*.53,.15,r-l,1.25,.10,sash)
        self.box(mid,(t+b)/2,.16,1.0,b-t,.09,sash)

    def row(self,t,b,openings):
        f=self.wall
        edge=0
        for l,r in openings:
            if l>edge:
                f.part(edge,t,l,b)
            self.window(l,t,r,b)
            edge=r
        if edge<self.w:
            f.part(edge,t,self.w,b)

    def elevation(self,rows,hoods=()):
        f=self.wall
        last=0
        for t,b,openings in rows:
            if t>last:
                f.part(0,last,self.w,t)
            self.row(t,b,openings)
            last=b
        if last<self.h:
            f.part(0,last,self.w,self.h)
        for l,t,r,b in hoods:
            self.hood(l,t,r,b)
        return f.finish('Powell Street • '+self.name)

    def hood(self,l,t,r,b):
        # Segmental canvas hoods. The curved edge stands clear of the sash.
        f=self.wall
        def point(q,dep):
            u=l+(r-l)*q
            v=b-(b-t)*math.sqrt(max(0,1-(2*q-1)**2))
            return (f.x(u),62.10+dep,f.z(v)),(u,v)
        for i in range(16):
            q0,q1=i/16,(i+1)/16
            a,ua=point(q0,-.46)
            b1,ub=point(q1,-.46)
            c,uc=point(q1,0)
            d,ud=point(q0,0)
            # Give the projecting fabric a band of the photographed hood.
            f.quad([a,b1,c,d],[ua,ub,uc,ud])


def three(xs,width):
    return [(x-width/2,x+width/2) for x in xs]


def wing(g,pixels,name,lo,hi,plane,centers,width,upper,main,lower,shops,hoods):
    e=Elevation(g,pixels,name,lo,hi,plane,.4,53)
    rows=[]
    if upper:
        t,b=upper
        rows.append((t,b,three(centers,width*.92)))
    for t,b in main:
        rows.append((t,b,three(centers,width)))
    t,b=lower
    rows.append((t,b,three(centers,width*1.12)))
    for t,b,openings in shops:
        rows.append((t,b,openings))
    return e.elevation(rows,hoods)


def build(g,data):
    p0main=[(435,496),(534,594),(634,695),(734,796),
            (835,898),(936,999),(1037,1102)]
    yield wing(g,data['p0'],'301 Powell',-41.4,-26.4,83.25,
        [120,235,350],42,(258,333),p0main,(1148,1215),
        [(1380,1510,three([108,235,358],87))],
        [(65,1290,155,1380),(191,1290,279,1380),(314,1290,403,1380)])
    p2main=[(451,513),(550,611),(648,711),(749,813),
            (850,917),(955,1027),(1063,1128)]
    yield wing(g,data['p2'],'Central wing',-15.7,.1,83.10,
        [140,250,365],43,(278,344),p2main,(1173,1245),
        [(1383,1510,[(66,157),(196,279),(321,404)])],
        [(66,1305,157,1383),(195,1305,280,1383),(320,1305,405,1383)])

    e=Elevation(g,data['p4'],'North wing',10.2,42.8,82.90,.4,53)
    centers=[110,235,355,575,680,785,890]
    rows=[(t,b,three(centers,46)) for t,b in
          [(310,383),(435,507),(565,649),(695,776),
           (820,904),(950,1030),(1078,1152)]]
    rows.append((1205,1297,three(centers,55)))
    rows.append((1418,1510,[(68,160),(186,283),(310,404),
                            (530,664),(681,813),(852,1010)]))
    yield e.elevation(rows,[(l,1330,r,1418)
                      for l,r in ((68,160),(186,283),(310,404))])

    for key,lo,hi,plane,centers,rows in (
        ('p1',-26.4,-15.7,99.35,[43,170,234,343],
         [(280,348),(435,523),(594,679),(746,844)]),
        ('p3',.1,10.2,99.80,[30,151,231,346],
         [(280,375),(454,564),(617,706),(767,866)]),
    ):
        e=Elevation(g,data[key],key+' court',lo,hi,plane,8.5,52.8)
        # The repeated lower courses in the rectified view follow the
        # unobstructed sash from the upper court.
        widths=[36,46,46,36]
        lower=[(t+420,b+420) for t,b in rows if t+420>=866 and b+420<1344]
        lower+= [(t+840,b+840) for t,b in rows if t+840>=1260 and b+840<1344]
        levels=sorted(set(rows+lower))
        openings=[(u-w/2,u+w/2) for u,w in zip(centers,widths)]
        yield e.elevation([(t,b,openings) for t,b in levels])

    # One continuous photo across each portico. The street-side canopy
    # carries its own lettering. Project it forward without an extra sign.
    f=Front(g,data['p3base'],'W',.1,10.2,82.90,.4,8.5)
    f.part(0,0,384,75)
    edge=0
    for a,b in ((37,110),(147,225),(261,342)):
        f.part(edge,75,a,320)
        f.part(a,75,b,320,.24,back=0)
        edge=b
    f.part(edge,75,384,320)
    yield f.finish('Powell Street • North portico')

    # A vehicle covers the lowest part of the entrance. Use the matching
    # bronze door and glass of the other portico for the hidden bays.
    atlas=np.concatenate([data['p1base'],data['p3base']],axis=1)
    f=Front(g,atlas,'W',-26.4,-15.7,83.25,.4,8.5)
    f.dx*=2
    f.part(0,0,384,63)
    f.part(0,63,384,144)
    f.part(0,144,131,248)
    f.part(293,144,384,248)
    # Sloping fabric with a vertical valance.
    for top,bottom,near,far in ((144,225,0,1.15),(225,248,1.15,1.15)):
        corners=[(131,bottom,far),(293,bottom,far),(293,top,near),(131,top,near)]
        f.quad([(f.x(x),62.10-d,f.z(y)) for x,y,d in corners],
               [(x,y) for x,y,d in corners])
        if near: continue
        for x,sign in ((131,1),(293,-1)):
            # A narrow return at the edge of the photographed canopy.
            f.quad([(f.x(x),62.1,f.z(144)),(f.x(x),62.1,f.z(248)),
                    (f.x(x),60.95,f.z(248)),(f.x(x),60.95,f.z(225))],
                   [(x,144),(x,248),(x+sign*4,248),(x+sign*4,225)])
    f.quad([(f.x(x),d,f.z(248)) for x,d in
            [(131,62.10),(293,62.10),(293,60.95),(131,60.95)]],
           [(131,250),(293,250),(293,248),(131,248)])
    f.part(0,248,131,274)
    f.part(293,248,384,274)
    f.part(0,274,131,320,0,(384+38,215,384+110,260))
    f.part(293,274,384,320,0,(384+262,215,384+335,260))
    f.part(131,248,293,320,.18,(384+145,213,384+219,301),0)
    yield f.finish('Powell Street • Westin entrance')
