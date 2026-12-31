"""Stockton Street west-facing elevations fitted to the Union Square scan."""
import math

def build(g, fronts=()):
    cuts=[]
    def box(y0,y1,x,depth,z0,z1,c):
        if y1>y0 and z1>z0:
            g.box(x+depth/2,(y0+y1)/2,(z0+z1)/2,depth,y1-y0,z1-z0,c)
    def face(y0,y1,x,z0,z1,c):
        if y1>y0 and z1>z0:
            g.quad((x,y0,z0),(x,y0,z1),(x,y1,z1),(x,y1,z0),c)
    def cut(y0,y1,x,top,base=.90):
        cuts.append((x-.12,x+3.0,y0-.04,y1+.04,base,top+.20))
    def glazing(y0,y1,x,z0,z1,seed):
        colors=(0x4b585c,0x505d61,0x48565a,0x4d595c,0x536064)
        face(y0,y1,x,z0,z1,colors[seed%5])
        face(y0,y1,x-.008,z0,z0+(z1-z0)*.035,0x424c4e)

    def window(y0,y1,x,z0,z1,stone,seed,ornate):
        rim=min(.16,(y1-y0)*.10)
        box(y0-rim,y0,x-.19,.31,z0-rim,z1+rim,stone)
        box(y1,y1+rim,x-.19,.31,z0-rim,z1+rim,stone)
        box(y0-rim,y1+rim,x-.23,.35,z1,z1+rim,stone)
        box(y0-rim*1.6,y1+rim*1.6,x-.34,.46,z0-rim,z0,stone)
        face(y0,y1,x-.015,z1-.12,z1,0x625e52)
        glazing(y0,y1,x-.035,z0,z1-.12,seed)
        mid=(y0+y1)/2
        box(mid-.035,mid+.035,x-.10,.12,z0,z1-.12,0x514e42)
        if ornate:
            box(y0,y1,x-.10,.12,z0+(z1-z0)*.62,z0+(z1-z0)*.62+.05,0x514e42)
    def tube(a,b,r0,r1,c,n=8):
        g.tube(a,b,r0,r1,c,sides=n)

    def ground(y0,y1,x,top,stone,sign,n):
        # Metal storefronts are shallow recesses with quiet neutral interiors.
        box(y0,y1,x+.86,.16,.08,top,0x514c44)
        box(y0,y1,x-.10,1.1,.10,.43,0x77736a)
        bay=(y1-y0)/n
        for i in range(n+1):
            y=y0+i*bay
            box(max(y0,y-.21),min(y1,y+.21),x-.13,1.12,.43,top-.55,stone)
        for i in range(n):
            a=y0+i*bay+.22
            b=y0+(i+1)*bay-.22
            mid=(a+b)/2
            face(a,b,x+.82,.44,top-.58,0x4b4942)
            face(a+.10,b-.10,x+.80,.65,top-.72,0x545047)
            box(a,b,x-.04,.92,.43,.55,0x80786a)
            box(a,b,x-.04,.92,top-.68,top-.54,0x686156)
            for y in (a,b-.07):
                box(y,y+.07,x-.15,.22,.50,top-.55,0x50493e)
            box(a,b,x-.15,.22,.49,.58,0x50493e)
            box(a,b,x-.15,.22,top-.65,top-.55,0x50493e)
            if i==n//2:
                box(mid-.045,mid+.045,x-.16,.21,.54,top-.59,0x50493e)
                for y in (mid-.13,mid+.13):
                    tube((x-.20,y,1.13),(x-.20,y,1.58),.018,.018,0x9b8c71,8)
            else:
                # Display glazing and a low ledge, with no repeated props.
                inset=(b-a)*.10
                box(a+inset,b-inset,x+.24,.45,.55,.89,0x6c6254)
                box(a+inset-.025,b-inset+.025,x+.21,.50,.89,.95,0x8d8171)
                box(a+inset,b-inset,x+.22,.48,1.20,1.24,0x827867)
                for y in (a+inset,b-inset-.035):
                    box(y,y+.035,x+.22,.47,.95,1.22,0x655c4d)
                face(a+inset+.05,b-inset-.05,x+.69,.95,1.20,0x5c584e)
        box(y0,y1,x-.20,1.20,top-.55,top,0x534b40)
        box(y0-.07,y1+.07,x-.26,1.28,top,top+.12,stone)
        if sign=='240 STOCKTON':
            # Gucci's dark canopy and small wordmark at the corner.
            mid=(y0+y1)/2
            box(mid-2.8,mid+2.8,x-.70,1.70,top-.61,top-.46,0x3d3932)
            g.text('GUCCI',x-.715,mid,top-.52,2.2,.31,0xd0c5ad,side='E')

    def facade(y0,y1,x,top,stone,trim,groundtop,floors,bays,sign=None,style='stone',base=0):
        box(y0,y1,x,.55,groundtop if base==0 else base,top,stone)
        if base==0:
            ground(y0,y1,x,groundtop,trim,sign,max(2,round((y1-y0)/4.2)))
        else:
            groundtop=base
        step=(top-1.20-groundtop)/floors
        bay=(y1-y0)/bays
        for floor in range(floors):
            z=groundtop+floor*step
            if style=='brick':
                box(y0,y1,x-.055,.62,z+.02,z+.08,0x907361)
            elif floor in (0,floors-1):
                box(y0,y1,x-.15,.70,z+.03,z+.20,trim)
            for j in range(bays):
                a=y0+j*bay
                inset=.18 if style=='brick' else .20
                z0=z+step*.18
                z1=z+step*.83
                window(a+bay*inset,a+bay*(1-inset),x,z0,z1,trim,
                       floor*11+j*7+3,style=='stone')
        if style=='stone':
            for j in range(bays+1):
                a=max(y0,y0+j*bay-.11)
                b=min(y1,y0+j*bay+.11)
                box(a,b,x-.12,.65,groundtop+.08,top-1.1,trim)
        box(y0,y1,x-.13,.69,top-1.2,top-.97,0x756b5c)
        box(y0-.1,y1+.1,x-.29,.9,top-.97,top-.65,trim)
        box(y0-.18,y1+.18,x-.43,3.35,top-.65,top-.33,trim)
        box(y0-.13,y1+.13,x-.32,3.25,top-.33,top-.12,stone)
        box(y0-.2,y1+.2,x-.44,3.4,top-.12,top,trim)
        for y in (y0,y1-.12):
            box(y,y+.12,x-.01,3,base,top-.65,stone)
        cut(y0,y1,x,top,base+.90)

    if 'stockton' in fronts:
        from union_materials import PANELS
        cut(-90.,-63.25,81.75,28.2,.05)
        cut(-24.05,-19.25,81.85,13.40,.05)
        for side,lo,hi,plane,base,top,*_ in PANELS:
            if side=='E':
                cut(lo,hi,plane,top,base+.9 if base>16 else .05)
        return cuts

    # Neiman Marcus at the Geary corner. Red granite checkerboard and
    # full-height glazed rotunda, with bronze glazing bars.
    y0,y1,x=-90.0,-63.25,81.75
    box(y0,y1,x,.65,.05,28.0,0x915749)
    tile=1.22
    ny=math.ceil((y1-y0)/tile)
    nz=math.ceil(28/tile)
    for j in range(ny):
        for k in range(nz):
            if (j+k)%2==0:
                a=y0+(y1-y0)*j/ny
                b=y0+(y1-y0)*(j+1)/ny
                z=28*k/nz
                face(a+.008,b-.008,x-.012,z+.008,28*(k+1)/nz-.008,0x9c6453)
    # The curved entrance reads as a faceted curtain wall.
    ga,gb=-76.2,-63.35
    for i in range(10):
        a=ga+(gb-ga)*i/10
        b=ga+(gb-ga)*(i+1)/10
        px=x-.05-.23*math.sin(math.pi*(i+.5)/10)
        for k in range(6):
            z0=.45+k*3.45
            glazing(a+.035,b-.035,px,z0,z0+3.32,i+k)
        box(a-.035,a+.035,px-.07,.13,.40,21.2,0x796653)
    for z in (.45,3.90,7.35,10.8,14.25,17.7,21.1):
        box(ga,gb,x-.32,.4,z,z+.095,0x796653)
    # Bronze-framed doors at the foot of the glazed rotunda.
    mid=(ga+gb)/2
    face(mid-1.35,mid+1.35,x-.32,.48,3.75,0x4c514c)
    for y in (mid-1.35,mid,mid+1.28):
        box(y,y+.07,x-.39,.20,.45,3.77,0x6c6050)
    box(mid-1.35,mid+1.35,x-.39,.20,3.65,3.77,0x6c6050)
    for y in (mid-.14,mid+.14):
        tube((x-.43,y,1.15),(x-.43,y,1.58),.018,.018,0x9b8c71,8)
    box(y0,y1,x-.17,.8,27.75,28.0,0xb67b62)
    g.text('NEIMAN MARCUS',x-.34,(ga+gb)/2,23.15,10,.63,0xe6d4b5,side='E')
    box(y0,y1,x-.25,3.3,28,28.20,0xb67b62)
    cut(y0,y1,x,28.2)

    # Geary to Maiden Lane, a pale podium and a brick tower behind it.
    facade(-42.85,-24.05,81.85,25.0,0xc1b8a6,0xd8cdb7,4.7,5,5,
           '180 STOCKTON','stone')
    facade(-42.10,-24.20,109.65,56.0,0x966e56,0xb28e72,25.0,8,5,
           None,'brick',base=25.0)
    # Low brick building immediately south of Maiden Lane.
    facade(-19.25,-5.75,81.85,18.65,0x9e7962,0xc3a68c,4.4,4,4,
           'STOCKTON', 'brick')
    # Historic ten-storey 240 Stockton at the Maiden Lane corner.
    facade(4.55,24.25,81.85,40.0,0xb5a38a,0xd4c3a7,5.1,9,6,
           '240 STOCKTON','stone')
    # Smaller stone frontage north of 240, keeping the Post Street gap open.
    facade(24.40,43.05,81.85,28.0,0xaaa08d,0xc6b9a2,4.6,6,6,
           '260 STOCKTON','stone')
    return cuts
