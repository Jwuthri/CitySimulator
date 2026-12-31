"""Measured curb runs around the park. u follows each street, v increases outward."""
import math,random
from union_detail import shade
from union_cars import car

def post_lamp(g,p,u,v):
    '''Paired lanterns on an iron standard at the Post Street curb.'''
    iron=0x26262a
    brass=0x8a7146
    def turn(x,z,h,r,s,col=iron):
        g.tube(p(x,v,z),p(x,v,h),r,s,col,14)
    turn(u,.16,.26,.35,.35)
    turn(u,.26,.52,.31,.28)
    turn(u,.52,.70,.28,.16)
    turn(u,.70,4.32,.15,.098)
    for h,r in ((.29,.34),(.56,.29),(.74,.18),(1.05,.17),(4.16,.16),(4.28,.18)):
        turn(u,h,h+.06,r,r,brass)
    turn(u,4.32,4.73,.14,.09)
    turn(u,4.73,4.87,.12,.01,brass)
    for sign in (-1,1):
        x=u+.51*sign
        for h in (4.27,4.48):
            g.tube(p(u,v,h),p(x,v,h+.07),.045,.038,iron)
        turn(x,4.17,4.58,.043,.084)
        turn(x,4.56,4.70,.08,.18)
        turn(x,4.7,4.74,.18,.18,brass)
        turn(x,4.74,4.93,.115,.20,0xd4d0bf)
        turn(x,4.93,5.13,.20,.151,0xe8e6d8)
        for j in range(6):
            a=math.pi*j/3
            def rim(r,h):
                return p(x+math.cos(a)*r,v+math.sin(a)*r,h)
            for l,r in ((rim(.12,4.74),rim(.2,4.93)),(rim(.2,4.93),rim(.16,5.13))):
                g.tube(l,r,.012,.012,iron,5)
        turn(x,5.13,5.18,.20,.19)
        turn(x,5.18,5.25,.185,.043,brass)
        turn(x,5.25,5.33,.04,.01)


def build(g, *, stockton=False, geary=False):
    cuts=[]
    rng=random.Random(1612)
    metal=0x334449
    paint=0xe6e1cf
    def street(side,lo,hi,inner,near,far,outer,base,grade,corner=False):
        vertical=side in 'WE'
        sign=1 if side in 'NE' else -1
        def p(u,v,z=0):
            a,b=(v*sign,u) if vertical else (u,v*sign)
            return (a,b,base+grade*u+z)
        a,b=p(lo,inner),p(hi,outer)
        cuts.append(tuple(t for i in range(2) for t in sorted((a[i],b[i])))+(-2.2,18.2))
        def strip(a,b,c,d,z,col):
            g.quad(p(a,c,z),p(b,c,z),p(b,d,z),p(a,d,z),col)
        def curb(a,b,v,z,h,col):
            g.quad(p(a,v,z),p(b,v,z),p(b,v,h),p(a,v,h),col)
        def patch(a,b,c,d,z,col):
            strip(a,b,c,d,z,col)
            for v in (c,d):curb(a,b,v,z,-3,col)
            for u in (a,b):g.quad(p(u,c,z),p(u,d,z),p(u,d,-3),p(u,c,-3),col)
        def box(u,v,z,w,d,h,col):
            g.box(*p(u,v,z),d if vertical else w,w if vertical else d,h,col)
        # Continuous road deck and dressed stone curbs. Cross-slopes are
        # minor here, but Powell rises nearly two metres across the plaza.
        patch(lo,hi,near,far,0,0x64605c)
        for c,d in ((inner,near),(far,outer)):
            patch(lo,hi,c,d,.145,0x91897f)
            nx=round((hi-lo)/1.64)
            ny=round((d-c)/1.38)
            du,dv=(hi-lo)/nx,(d-c)/ny
            for i in range(nx):
                for j in range(ny):
                    u,v=lo+du*i,c+dv*j
                    col=0xb6ada1 if side!='N' or c==inner else 0xb6937c
                    strip(u+.015,u+du-.015,v+.012,v+dv-.012,.16,shade(col,rng.uniform(.94,1.04)))
        for v,s in ((near,-1),(far,1)):
            strip(lo,hi,v,v+s*.32,.17,0xc9bfae)
            strip(lo,hi,v,v-s*.33,.008,0x817c73)
            for u in range(lo+8,hi-5,19):
                strip(u-.50,u+.50,v-s*.04,v-s*.38,.022,0x414447)
                for i in range(12):
                    a=u-.47+i*.08
                    strip(a,a+.025,v-s*.04,v-s*.38,.028,0x828080)
        center=(near+far)*.5
        if side=='W':
            # Paired rails and slot for the two Powell cable car tracks.
            for t in (center-1.68,center+1.68):
                strip(lo,hi,t-1.56,t+1.56,.012,0x948474)
                for v in (t-.545,t,t+.545):
                    strip(lo,hi,v-.103,v+.103,.026,0x343534)
                    for s in (-1,1):strip(lo,hi,v+s*.04,v+s*.092,.036,0xbbb5a7)
        elif side=='E':
            strip(lo,hi,near+.6,near+3.9,.012,0xb75243)
            strip(lo,hi,near+3.9,near+4,.022,paint)
        else:
            strip(lo,hi,center-.062,center+.062,.016,0xe3b553)
        for v in (near+2.9,far-2.9):
            if side=='E' and v<near+3:continue
            for u in range(lo+5,hi-7,7):strip(u,u+3,v-.065,v+.065,.04,paint)
        crossings=(hi-3.9,) if corner else (lo+.72,hi-3.9)
        for u in crossings:
            for i in range(int(far-near)):
                strip(u,u+3.2,near+i+.06,near+i+.60,.05,paint)
        if corner:return
        # Fluted green street lights with globe luminaires, brass collars and
        # transverse arms. Keep the central storefront sightlines open.
        lamps=(-57,-38,-16,16,37,57) if side=='N' else range(lo+7,hi-4,23)
        for u in lamps:
            if side=='N':
                post_lamp(g,p,u,far+.56)
                continue
            v=far+.56
            def pipe(h,k,a,b,c):
                g.tube(p(u,v,h),p(u,v,k),a,b,c,12)
            pipe(.16,.32,.28,.26,metal)
            pipe(.32,1.04,.21,.155,metal)
            pipe(1.04,5.4,.104,.076,metal)
            for z in (1,1.18,4.55,4.78,5.33):pipe(z,z+.07,.145,.145,0x796e50)
            g.tube(p(u,v-.68,4.98),p(u,v+.68,4.98),.057,.057,metal)
            for dv,z in ((-.62,5.08),(.62,5.08),(0,5.49)):
                for j in range(6):
                    a,b=math.pi*j/6,math.pi*(j+1)/6
                    g.tube(p(u,v+dv,z-.235*math.cos(a)),p(u,v+dv,z-.235*math.cos(b)),
                           max(.005,.18*math.sin(a)),max(.005,.18*math.sin(b)),0xe8e5ca,9)
        if side in 'NS':
            for u in range(lo+10,hi-6,12):
                v=near-.72
                for i in range(6):
                    box(u,v-.22+.088*i,.63,2.18,.076,.065,0x946543)
                for dx in (-.85,.85):
                    box(u+dx,v,.39,.072,.45,.46,metal)
                    box(u+dx,v-.22,.75,.072,.084,.7,metal)
                for i in range(3):box(u,v-.22,.82+i*.13,2.18,.071,.105,0x946543)
        spaces={'N':[-52,-44,-27,-16,7,31,45,53],'S':[-51,-42,-22,15,34,49],
                'E':[-33,-23,-12,8,25,35],'W':[-32,-18,20,30]}
        for i,u in enumerate(spaces[side]):
            v=far-1.52 if i%3 or side=='E' else near+1.48
            if side=='W':v=near+1.4
            # Transform from a flat chassis into the measured street slope.
            start=len(g.points)
            car(g,*p(u,v),math.pi/2 if vertical else math.pi,rng.randint(0,99999))
            for j in range(start,len(g.points)):
                x,y,z=g.points[j]
                g.points[j]=(x,y,z+grade*((y if vertical else x)-u))
    street('N',-63,63,41.85,43.52,57.65,62.8,.35,-.0042)
    street('S',-62,63,42,43.70,57.48,62.55,-.043,.004)
    street('W',-42,42,62,64,78.7,83.45,-.156,.0235)
    street('E',-42,42,62,65,76.4,82.17,.38,.0097)
    # Carry the sidewalk around both Geary corners so scanned traffic and
    # rough street triangles don't project in front of the new storefronts.
    if stockton:
        street('E',-90,-63,64.5,65.2,76.4,82.17,.18,-.005,corner=True)
    if geary:
        street('S',-111,-82,43,43.7,57.48,62.55,-.043,.004,corner=True)
    return cuts
