"""Geary Street elevations, surveyed from the square.

Positive pixel coordinates follow the view from the park, east to west.
Glazing is recessed behind the stone or metal frame. The front entrance
canopy is a separate projecting assembly.
"""
from post.survey import Front


def trim_box(g, wall, plane, l, r, t, b, projection, depth, color):
    """A projecting rail or sill in the wall's survey coordinates."""
    x0,x1=sorted((wall.x(l),wall.x(r)))
    z0,z1=sorted((wall.z(t),wall.z(b)))
    if x1>x0 and z1>z0:
        g.box((x0+x1)/2,-plane+projection-depth/2,(z0+z1)/2,
              x1-x0,depth,z1-z0,color)


def openings(wall, rows, columns, depth):
    """Fill an elevation with continuous masonry and inset glazing."""
    p=wall.part
    last=0
    for t,b in rows:
        if t>last:
            p(0,last,wall.w,t)
        edge=0
        for l,r in columns:
            if l>edge:
                p(edge,t,l,b)
            p(l,t,r,b,depth,back=0)
            edge=r
        if edge<wall.w:
            p(edge,t,wall.w,b)
        last=b
    if last<wall.h:
        p(0,last,wall.w,wall.h)


def stone(g,data):
    plane=62.2
    wall=Front(g,data['stone'],'S',20,63,plane,.45,47.2)
    cols=[(l,l+56) for l in (143,248,353,458,563,669,775,882)]
    rows=[(159,220),(260,319),(361,423),(464,527),(564,628),
          (666,727),(767,877),(919,1028)]
    p=wall.part
    p(0,0,wall.w,rows[0][0])
    for i,(t,b) in enumerate(rows):
        edge=0
        for l,r in cols:
            p(edge,t,l,b)
            p(l,t,r,b,.22,back=0)
            trim_box(g,wall,plane,l-2,r+2,b-1,b+2,.045,.14,0xb7b9b6)
            edge=r
        p(edge,t,wall.w,b)
        bottom=rows[i+1][0] if i+1<len(rows) else 1040
        p(0,b,wall.w,bottom)
    # Storefronts and display windows are recessed into the limestone.
    t,b=1064,1199
    p(0,1040,wall.w,t)
    edge=0
    for l,r,top in ((35,204,1064),(241,319,1138),(350,405,1140),
                    (445,622,1069),(655,720,1137),(760,825,1137),
                    (870,1045,1068)):
        if l>edge:
            p(edge,t,l,wall.h)
        if top>t:
            p(l,t,r,top)
        p(l,top,r,wall.h,.28,back=0)
        trim_box(g,wall,plane,l,r,top,top+2,.045,.20,0x5a5853)
        edge=r
    p(edge,t,wall.w,wall.h)
    # Separate display glass is framed in dark bronze.
    for l,r,t in ((241,319,1138),(350,405,1140),(655,720,1137),(760,825,1137)):
        for a,b in ((l,l+2),(r-2,r)):
            trim_box(g,wall,plane,a,b,t,1199,.025,.18,0x504942)
    yield wall.finish("Geary • limestone and boutiques")


def curtain(g,data,key,lo,hi,plane):
    wall=Front(g,data[key],'S',lo,hi,plane,.45,34.7)
    # Five levels of glazing. Slim metal rails sit ahead of the glass.
    w=wall.w
    rows=[(24,139),(171,285),(318,432),(462,575),(607,718)]
    if key=='glass_c':
        rows=[(20,140),(167,282),(310,426),(454,570),(597,667)]
    p=wall.part
    last=0
    for t,b in rows:
        if t>last:p(0,last,w,t)
        p(0,t,w,b,.075,back=0)
        trim_box(g,wall,plane,0,w,b-2,b+1,.035,.13,0x727d81)
        last=b
    p(0,last,w,wall.h)
    # Vertical glazing bars and the structural perimeter.
    divisions=6 if key=='glass_c' else (4 if key=='glass_e' else 5)
    for i in range(divisions+1):
        u=w*i/divisions
        l,r=max(0,u-2),min(w,u+2)
        trim_box(g,wall,plane,l,r,0,rows[-1][1],.04,.16,0x68757a)
    if key!='glass_c':
        # Door and display surrounds at street level.
        for u in ((.13,.34,.63,.87) if key=='glass_w' else (.20,.45,.77)):
            x=w*u
            trim_box(g,wall,plane,x-1.5,x+1.5,773,918,.035,.13,0x514e47)
    yield wall.finish("Geary • "+key.replace('_',' '))
    if key=='glass_c':
        # Curved, glazed entrance canopy and its exposed radial ribs.
        import math
        center=(lo+hi)/2
        span=min(13.5,hi-lo-.4)
        def roof(x,front,drop=0):
            f=math.cos((x-center)*math.pi/span)
            reach=2.8+1.1*f if front else .05
            return (x,-plane+reach,5.80+.28*f-.10*reach-drop)
        for i in range(16):
            a=center-span/2+span*i/16
            b=center-span/2+span*(i+1)/16
            g.quad(roof(a,False),roof(b,False),roof(b,True),roof(a,True),0x536369)
            g.quad(roof(a,True),roof(b,True),roof(b,True,.22),roof(a,True,.22),0x504b43)
            if i%2==0:
                g.tube(roof(a,False),roof(a,True),.048,.048,0x61594b,8)
        for x in (center-span*.41,center+span*.41):
            g.tube((x,-plane+.04,7.15),roof(x,True),.027,.027,0x50514b,8)


def historic(g,data):
    plane=62.2
    wall=Front(g,data['historic'],'S',-61,-39,plane,.45,26)
    cols=[(l,r) for l,r in ((112,179),(207,258),(294,345),
                             (404,442),(459,498),(514,553))]
    rows=[(100,146),(180,229),(263,312),(346,395),(430,478),(513,559)]
    openings(wall,rows,cols,.17)
    for t,b in rows:
        for l,r in cols:
            trim_box(g,wall,plane,l-3,r+3,b-1,b+2,.045,.19,0xc7c0b1)
    yield wall.finish("Geary • historic shops")


def corner(g,data):
    plane=62.25
    wall=Front(g,data['corner'],'S',-111.3,-81.9,plane,.45,32.1)
    # Each bay splays slightly toward the street. Follow the stone piers
    # per floor and keep the mullions already visible in the photograph.
    bands=[
        (248,282,[(68,225),(276,431),(481,634),(689,715)]),
        (326,365,[(64,222),(273,428),(477,632),(686,715)]),
        (407,451,[(61,218),(270,427),(476,628),(683,711)]),
        (490,527,[(59,216),(268,424),(474,625),(681,709)]),
        (576,613,[(59,214),(265,422),(471,623),(680,706)]),
        (659,713,[(48,212),(258,421),(469,629),(684,711)]),
        (748,856,[(41,210),(253,422),(467,628),(666,732)])]
    last=0
    for t,b,cols in bands:
        wall.part(0,last,wall.w,t)
        edge=0
        for l,r in cols:
            wall.part(edge,t,l,b)
            wall.part(l,t,r,b,.24,back=0)
            if b<800:
                trim_box(g,wall,plane,l-2,r+2,b,b+2,.055,.3,0xb7a38b)
            edge=r
        wall.part(edge,t,wall.w,b)
        last=b
    wall.part(0,last,wall.w,wall.h)
    yield wall.finish("Geary • ornamented corner")


def build(g,data):
    yield from stone(g,data)
    yield from curtain(g,data,'glass_e',0,20,62.75)
    yield from curtain(g,data,'glass_c',-15,0,65.55)
    yield from curtain(g,data,'glass_w',-39,-15,62.85)
    yield from historic(g,data)
    yield from corner(g,data)
