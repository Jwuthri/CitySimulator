"""Stockton Street west-facing elevations fitted to the Union Square scan."""
import math

def build(g):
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
        colors=(0x44565d,0x4b5e65,0x53666b,0x405158,0x59686c)
        face(y0,y1,x,z0,z1,colors[seed%5])
        w,h=y1-y0,z1-z0
        if seed%4:
            c=(0x627277,0x5a6c73,0x66747a)[seed%3]
            g.quad((x-.009,y0+w*.10,z1-h*.31),
                   (x-.009,y0+w*.28,z1-h*.31),
                   (x-.009,y0+w*.67,z1-h*.03),
                   (x-.009,y0+w*.49,z1-h*.03),c)
        face(y0,y1,x-.013,z0,z0+h*.07,0x364348)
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
    def ground(y0,y1,x,top,stone,sign,n):
        box(y0,y1,x,.62,.08,top,stone)
        box(y0,y1,x-.13,.75,.10,.49,0x777368)
        bay=(y1-y0)/n
        for i in range(n):
            a=y0+i*bay+.22
            b=y0+(i+1)*bay-.22
            glazing(a,b,x-.025,.55,top-.88,i+4)
            box(a,b,x-.15,.19,.52,.65,0x625747)
            box(a,b,x-.15,.19,top-1.00,top-.86,0x625747)
            mid=(a+b)/2
            box(mid-.045,mid+.045,x-.16,.2,.65,top-.9,0x625747)
            if i==n//2:
                for y in (mid-.15,mid+.15):
                    box(y-.022,y+.022,x-.25,.11,1.36,1.90,0xb49b6f)
            else:
                box(a+.16,b-.16,x-.10,.1,.69,.89,0x8e826d)
                for j in range(2):
                    y=a+(b-a)*(.28+.41*j)
                    box(y-.12,y+.12,x-.105,.1,.89,1.19+.12*((i+j)%3),0xb1a48b)
        box(y0,y1,x-.29,.91,top-.84,top,0x50483d)
        if sign:
            g.text(sign,x-.305,(y0+y1)/2,top-.43,min(y1-y0-1,len(sign)*.48),
                   .42,0xe1d4b6,side='E')
        box(y0-.08,y1+.08,x-.39,1.05,top,top+.19,stone)
    def facade(y0,y1,x,top,stone,trim,groundtop,floors,bays,sign=None,style='stone',base=0):
        box(y0,y1,x,.55,base,top,stone)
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
                face(a+.008,b-.008,x-.012,z+.008,28*(k+1)/nz-.008,0xa66c57)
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
