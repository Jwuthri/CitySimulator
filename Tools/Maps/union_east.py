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
    def tube(a,b,r0,r1,c,n=8):
        g.tube(a,b,r0,r1,c,sides=n)

    def merchandise(y,x,z,i):
        # Tiered display blocks with shaped leather goods and metal accents.
        box(y-.37,y+.37,x-.06,.36,z,z+.13,0x968469)
        box(y-.30,y+.30,x-.02,.28,z+.13,z+.18,0x665a47)
        col=(0x845e4a,0x665e50,0x977c60)[i%3]
        box(y-.21,y+.21,x-.035,.23,z+.18,z+.47,col)
        box(y-.18,y+.18,x-.045,.25,z+.47,z+.50,0xb0956e)
        for dy in (-.12,.12):
            tube((x+.07,y+dy,z+.49),(x+.07,y+dy,z+.61),.018,.018,0xad9768,6)
        tube((x+.07,y-.12,z+.61),(x+.07,y+.12,z+.61),.018,.018,0xad9768,6)
        box(y-.055,y+.055,x-.055,.03,z+.32,z+.37,0xc0a36e)

    def ground(y0,y1,x,top,stone,sign,n):
        box(y0,y1,x+.55,.17,.08,top,0x51483d)
        box(y0,y1,x-.13,.85,.10,.49,0x777368)
        box(y0,y1,x-.08,.80,top-.92,top,0x50483d)
        bay=(y1-y0)/n
        for i in range(n+1):
            y=y0+i*bay
            box(max(y0,y-.19),min(y1,y+.19),x-.18,.90,.49,top-.9,stone)
            box(max(y0,y-.23),min(y1,y+.23),x-.23,.94,.49,.72,stone)
        for i in range(n):
            a=y0+i*bay+.22
            b=y0+(i+1)*bay-.22
            mid=(a+b)/2
            face(a,b,x+.53,.52,top-.94,0x28393e if i%2 else 0x2b3a44)
            face(a+.11,b-.11,x+.515,.85,top-1.13,0x344e59 if i%2 else 0x3c5057)
            w=b-a
            face(a+.11,b-.11,x+.445,top-1.85,top-1.40,0x58717d)
            g.quad((x+.4,a+.09,1.7),(x+.4,a+w*.2,1.7),
                   (x+.4,a+w*.67,top-1.28),(x+.4,a+w*.5,top-1.28),0x52686e)
            box(a,b,x-.08,.63,.49,.62,0x94826a)
            box(a,b,x-.08,.64,top-1.10,top-.93,0x8e7a5f)
            for k in range(3):
                y=a+(b-a)*(.17+k*.33)
                box(y-.09,y+.09,x+.13,.20,top-1.13,top-1.10,0xe4cfa2)
            for y in (a,b-.07):
                box(y,y+.07,x-.19,.29,.62,top-.93,0x60523e)
            box(a,b,x-.19,.29,.61,.72,0x60523e)
            box(a,b,x-.19,.29,top-1.27,top-1.17,0x60523e)
            if i==n//2:
                box(mid-.045,mid+.045,x-.20,.30,.65,top-1.17,0x60523e)
                for y in (mid-.15,mid+.15):
                    tube((x-.25,y,1.36),(x-.25,y,1.90),.026,.026,0xb49b6f,6)
                box(a,b,x-.26,.35,.49,.56,0xaaa08a)
            else:
                box(a+.18,b-.18,x+.02,.48,.63,.89,0x8e826d)
                merchandise(mid-(b-a)*.20,x+.08,.90,i)
                merchandise(mid+(b-a)*.20,x+.08,.90,i+1)
            # A narrow reflected strip runs along the upper transom.
            face(a+.08,b-.08,x-.025,top-1.16,top-.97,0x697577)
            g.quad((x-.03,a+.10,top-1.15),(x-.03,a+(b-a)*.26,top-1.15),
                   (x-.03,a+(b-a)*.39,top-.98),(x-.03,a+(b-a)*.25,top-.98),0x87908b)
        box(y0,y1,x-.29,.91,top-.84,top,0x50483d)
        if sign:
            g.text(sign,x-.305,(y0+y1)/2,top-.43,min(y1-y0-1,len(sign)*.48),
                   .42,0xe1d4b6,side='E')
        box(y0-.08,y1+.08,x-.39,1.05,top,top+.19,stone)
        if sign=='240 STOCKTON':
            # Bronze arched entrance moulding under the stone canopy.
            r=min(bay*.40,1.45)
            for k in range(14):
                a=math.pi*k/14
                b=math.pi*(k+1)/14
                def arc(t,r):
                    return (x-.225,mid+r*math.cos(t),top-1.73+.48*r*math.sin(t))
                g.quad(arc(a,r),arc(b,r),arc(b,r+.09),arc(a,r+.09),0xa38d64)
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
    # Warm display niches at the rotunda base, behind bronze jambs.
    for i in range(7):
        a=ga+(gb-ga)*i/7+.09
        b=ga+(gb-ga)*(i+1)/7-.09
        mid=(a+b)/2
        px=x-.31
        face(a,b,px,.62,3.77,0x655745)
        face(a+.08,b-.08,px-.012,.91,3.54,0x75644c)
        box(a,b,px-.13,.26,.55,.72,0x8e7b5d)
        box(a,b,px-.13,.26,3.57,3.72,0x79674e)
        for y in (a,b-.055):
            box(y,y+.055,px-.14,.23,.65,3.68,0x766349)
        box(mid-.15,mid+.15,px-.13,.17,3.51,3.54,0xe4c998)
        if i==3:
            box(mid-.035,mid+.035,px-.16,.21,.70,3.55,0x78644a)
            for y in (mid-.13,mid+.13):
                tube((px-.18,y,1.31),(px-.18,y,1.88),.023,.023,0xb49b6f,6)
        else:
            box(a+.16,b-.16,px-.07,.19,.73,1.02,0x9a886c)
            # Sculpted handbag on its upholstered pedestal.
            box(mid-.24,mid+.24,px-.11,.16,1.02,1.37,
                (0x956d50,0xb19873,0x6d554a)[i%3])
            tube((px-.05,mid-.16,1.37),(px-.05,mid-.12,1.52),.019,.019,0xbaa06f,6)
            tube((px-.05,mid-.12,1.52),(px-.05,mid+.12,1.52),.019,.019,0xbaa06f,6)
            tube((px-.05,mid+.12,1.52),(px-.05,mid+.16,1.37),.019,.019,0xbaa06f,6)
            box(mid-.05,mid+.05,px-.12,.025,1.17,1.23,0xc1a572)
        face(a+.08,b-.08,px-.025,3.36,3.52,0x707b79)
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
