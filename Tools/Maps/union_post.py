"""Post Street north frontage, fitted to the Union Square scan in local metres.

Geometry is deliberately shallow at the street wall. The cut volumes returned
by build() remove damaged scan faces behind it, while the roof lips and side
returns bridge the seam into the remaining survey.
"""
import math

STONE = 0xcfc5b2
SHADOW = 0x686457
BRONZE = 0x554e43
DARK = 0x303c41
GLASS = (0x465760, 0x4d5f66, 0x53636a, 0x43525a, 0x596970)
LIT = 0xb4aa8f

def build(g, fronts=()):
    street_view="post" in fronts
    cuts = []

    def box(x0, x1, yfront, depth, z0, z1, color):
        if x1 > x0 and z1 > z0:
            g.box((x0+x1)/2, yfront+depth/2, (z0+z1)/2,
                  x1-x0, depth, z1-z0, color)

    def face(x0, x1, y, z0, z1, color):
        if x1 > x0 and z1 > z0:
            g.quad((x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1),color)

    def pane(x0, x1, y, z0, z1, seed):
        # Neutral glazing. Reflections come from the projected survey texture.
        face(x0,x1,y,z0,z1,GLASS[seed % len(GLASS)])
        face(x0,x1,y-.008,z0,z0+(z1-z0)*.035,0x414c50)

    def window(x0, x1, y, z0, z1, stone, seed, ornate=False):
        # Stone jambs stand proud of the glass; the inner reveals catch shade.
        w = x1-x0
        if w < .25:
            return
        rim = min(.18,w*.10)
        box(x0-rim,x0,y-.19,.29,z0-rim,z1+rim,stone)
        box(x1,x1+rim,y-.19,.29,z0-rim,z1+rim,stone)
        box(x0-rim,x1+rim,y-.21,.31,z1,z1+rim,stone)
        box(x0-rim*1.5,x1+rim*1.5,y-.32,.43,z0-rim,z0,stone)
        face(x0,x1,y-.025,z1-.12,z1,SHADOW)
        pane(x0,x1,y-.04,z0,z1-.12,seed)
        box((x0+x1)/2-.035,(x0+x1)/2+.035,y-.09,.09,z0,z1-.12,BRONZE)
        if ornate:
            box(x0,x1,y-.09,.09,z0+(z1-z0)*.63,z0+(z1-z0)*.63+.055,BRONZE)

    def tube(a,b,r0,r1,c,n=8):
        g.tube(a,b,r0,r1,c,sides=n)

    def storefront(x0, x1, y, ztop, stone, sign, count, seed):
        # Deep bronze-framed retail openings. The quiet interior planes sit
        # behind the facade and are visible through the survey glass projection.
        if sign=='TIFFANY & CO.':
            count=7  # Match the seven surveyed ground-floor bays.
        box(x0,x1,y+.86,.15,.10,ztop,0x55524c)
        box(x0,x1,y-.10,1.1,.10,.43,0x77736a)
        width=(x1-x0)/count
        for i in range(count+1):
            x=x0+i*width
            half=.18 if sign=='TIFFANY & CO.' else .23
            box(max(x0,x-half),min(x1,x+half),y-.13,1.12,.43,ztop-.62,stone)
        for i in range(count):
            a=x0+i*width+.20
            b=x0+(i+1)*width-.20
            if b<=a: continue
            mid=(a+b)/2
            # Warm grey interior, dark metal reveals, stone threshold.
            face(a,b,y+.82,.44,ztop-.66,0x4c4943)
            face(a+.10,b-.10,y+.80,.66,ztop-.79,0x55514a)
            box(a,b,y-.04,.92,.43,.55,0x80786a)
            box(a,b,y-.04,.92,ztop-.77,ztop-.63,0x686156)
            for x in (a,b-.07):
                box(x,x+.07,y-.15,.22,.50,ztop-.64,0x514b40)
            box(a,b,y-.15,.22,.49,.58,0x514b40)
            box(a,b,y-.15,.22,ztop-.73,ztop-.63,0x514b40)
            if i==count//2:
                box(mid-.045,mid+.045,y-.16,.21,.54,ztop-.67,0x514b40)
                for x in (mid-.13,mid+.13):
                    tube((x,y-.20,1.13),(x,y-.20,1.58),.018,.018,0x9b8c71,8)
                box(a,b,y-.17,.32,.43,.49,0x888278)
            else:
                # Low, glazed display counter with slim metal edges. Keep the
                # merchandise small relative to the full-height window.
                inset=(b-a)*(.13 if sign=='TIFFANY & CO.' else .08)
                l,r=a+inset,b-inset
                box(l,r,y+.23,.46,.55,.91,0x6d6254)
                box(l-.025,r+.025,y+.20,.50,.91,.96,0x938778)
                box(l,r,y+.21,.49,1.24,1.28,0x8a8172)
                for x in (l,r-.035):
                    box(x,x+.035,y+.21,.47,.96,1.25,0x655c4d)
                face(l+.06,r-.06,y+.70,.96,1.24,0x5d5950)
                if sign=='TIFFANY & CO.':
                    # Pale neutral velvet and a few small jewelry mounts.
                    for j in range(3):
                        x=l+(r-l)*(.20+.30*j)
                        box(x-.11,x+.11,y+.34,.19,.97,1.025,0x92938b)
                        box(x-.035,x+.035,y+.39,.08,1.025,1.09,0xb9ad94)
                elif sign=='SAKS FIFTH AVENUE' and i%3==0:
                    # A fabric display panel on a slender rail, set back.
                    x=mid
                    box(x-.025,x+.025,y+.65,.05,1.28,2.48,0x716a5f)
                    box(x-.32,x+.32,y+.58,.10,1.59,2.35,0x68615a)
                else:
                    box(mid-.19,mid+.19,y+.37,.22,.97,1.06,0x837968)
            if sign=='TIFFANY & CO.':
                # Deep display surrounds on the two end bays and narrow bronze
                # lines distinguish the central doors from the full-height glass.
                if i in (0,count-1):
                    box(a+.08,b-.08,y+.105,.14,2.94,6.97,0x719590)
                    box(a+.16,b-.16,y+.068,.08,3.08,6.84,0x91b4ae)
                    box(a+.17,b-.17,y+.014,.065,3.08,3.12,0xb8c4bf)
                for zz in (3.0,6.95):
                    box(a,b,y-.135,.16,zz,zz+.055,0x817667)
                if i!=count//2:
                    box(a+.14,b-.14,y+.12,.29,1.25,1.29,0xb0a388)
                    for f in (.25,.5,.75):
                        xx=a+(b-a)*f
                        tube((xx,y+.31,1.29),(xx,y+.31,1.47),.055,.092,0xaca9a0,10)
                        tube((xx,y+.31,1.47),(xx,y+.31,1.525),.092,.033,0xc7c1ac,10)
                    for n in range(5):
                        xx=a+(b-a)*(.1+.2*n)
                        box(xx-.026,xx+.026,y+.085,.12,6.90,6.93,0xffecca)
            # Narrow transom and recessed glazing stop.
            box(a,b,y-.12,.18,ztop-1.03,ztop-.97,0x595145)
        fascia=stone if sign=='TIFFANY & CO.' else 0x534b40
        box(x0,x1,y-.20,1.20,ztop-.64,ztop,fascia)
        if sign=='TIFFANY & CO.':
            g.text('TIFFANY & CO.',(x0+x1)/2,y-.215,ztop-.31,3.7,.32,0x49463f,side='N')
        box(x0-.07,x1+.07,y-.26,1.28,ztop,ztop+.12,stone)

    def straight(x0,x1,y,top,stone,trim,kind,sign,ground,stories,bays):
        if street_view:
            cuts.append((x0-.08,x1+.08,y-.10,y+2.9,.90,top+.20))
            return
        # Wall backing stops below the roof. Thin projections describe the
        # courses, recesses and stone mouldings seen in the survey.
        box(x0,x1,y,.52,ground,top,stone)
        storefront(x0,x1,y-.045,ground,trim,sign,max(2,round((x1-x0)/4.8)),13)
        story=(top-ground-1.45)/stories
        bay=(x1-x0)/bays
        for floor in range(stories):
            z=ground+floor*story
            if kind == 'saks':
                box(x0,x1,y-.085,.63,z+.05,z+.14,0xb4aa98)
            elif floor in (0,stories-1):
                box(x0,x1,y-.13,.68,z+.04,z+.21,trim)
            for col in range(bays):
                a=x0+col*bay
                margin=bay*(.20 if kind=='tiffany' else .17)
                z0=z+story*.17
                z1=z+story*.84
                if kind=='saks' and floor in (1,2,3):
                    # Broad blind limestone panels distinguish the Saks front.
                    left,right=a+.13,a+bay-.13
                    box(left,right,y-.035,.54,z0-.38,z1+.39,0xb8ae9d)
                    box(left+.075,right-.075,y-.075,.58,z0-.30,z1+.30,stone)
                    box(left,left+.09,y-.15,.66,z0-.38,z1+.39,trim)
                    box(right-.09,right,y-.15,.66,z0-.38,z1+.39,trim)
                    box(left,right,y-.16,.67,z1+.29,z1+.39,trim)
                    box(left,right,y-.19,.70,z0-.38,z0-.28,trim)
                else:
                    window(a+margin,a+bay-margin,y,z0,z1,trim,
                           floor*19+col*7+stories,kind!='tiffany')
                if kind=='tiffany':
                    # Bronze spandrel panels between the square window bays.
                    face(a+margin,a+bay-margin,y-.018,z+.23,z+story*.13,BRONZE)
            if kind == 'saks':
                for col in range(0,bays+1,3):
                    x=x0+col*bay
                    box(max(x0,x-.19),min(x1,x+.19),y-.25,.77,z+.10,z+story,trim)
        # Multi-step cornice and coping. The deep cap bridges to uncut roof.
        box(x0,x1,y-.13,.72,top-1.38,top-1.15,SHADOW)
        box(x0-.12,x1+.12,y-.27,.91,top-1.15,top-.84,trim)
        box(x0-.22,x1+.22,y-.43,3.3,top-.84,top-.55,trim)
        box(x0-.18,x1+.18,y-.35,3.3,top-.55,top-.14,stone)
        box(x0-.24,x1+.24,y-.44,3.4,top-.14,top,trim)
        for x in (x0,x1-.13):
            box(x,x+.13,y-.02,3.0,.06,top-.55,stone)
        cuts.append((x0-.08,x1+.08,y-.10,y+2.9,.90,top+.20))

    # Saks Fifth Avenue. Rounded corner at Powell leads into the straight wall.
    straight(-61.8,-13.6,62.20,30.40,0xcac2b3,0xe1d7c4,
             'saks','SAKS FIFTH AVENUE',6.10,5,12)
    cx,cy,r=-61.8,65.4,3.2
    n=8
    def arc(t,z,rad=r):
        return (cx+rad*math.cos(t),cy+rad*math.sin(t),z)
    for i in range(n):
        a=math.pi+math.pi*.5*i/n
        b=math.pi+math.pi*.5*(i+1)/n
        def band(z0,z1,rad,color):
            g.quad(arc(a,z0,rad),arc(b,z0,rad),arc(b,z1,rad),arc(a,z1,rad),color)
        band(.10,30.40,r,0xcac2b3)
        band(.12,.55,r+.12,SHADOW)
        for z in (5.25,10,14.75,19.5,24.25,28.95,29.75,30.17):
            band(z,z+.19,r+.25,0xe1d7c4)
            g.quad(arc(a,z,r),arc(a,z,r+.25),arc(b,z,r+.25),arc(b,z,r),0xb6ae9e)
        for floor in range(6):
            z0=.8 if floor==0 else 5.95+(floor-1)*4.75
            z1=4.4 if floor==0 else z0+3.12
            aa=a+(b-a)*.08
            bb=b-(b-a)*.08
            g.quad(arc(aa,z0,r+.025),arc(bb,z0,r+.025),
                   arc(bb,z1,r+.025),arc(aa,z1,r+.025),GLASS[(i+floor)%5])
    cuts.append((-65.15,-61.75,62.10,67.0,.90,30.60))

    # Tiffany's limestone and dark metal grid, with a tall, regular upper wall.
    straight(-13.55,8.90,62.27,44.20,0xb9ac97,0xd3c4ac,
             'tiffany','TIFFANY & CO.',8.25,10,6)
    # A restrained Tiffany-blue entrance surround.
    if not street_view:box(-5.65,1.0,61.89,.28,.50,.67,0x83aead)
    # Small adjoining masonry shops.
    straight(9.02,20.38,62.22,18.65,0xbda47d,0xdac5a2,
             'shop',None,4.7,4,4)
    straight(20.45,26.94,62.22,18.80,0xc6bcaa,0xe2d6bf,
             'shop',None,4.7,4,3)

    # Apple Union Square. Tall sliding glass doors, a steel perimeter and a
    # two-level interior suggested through the reflective glass.
    x0,x1,y,top=27.08,60.85,61.33,13.30
    if 'apple' in fronts:
        cuts.append((x0-.04,x1+.04,y-.10,y+3.8,.22,top+.20))
        return cuts
    # The sliding glass wall is almost frameless. Set the quieter interior
    # surfaces behind it so the entrance reads as a deep, open room.
    box(x0,x1,y+2.45,.22,.08,top,0x74726b)
    box(x0,x1,y-.02,2.70,.08,.37,0x99958a)
    box(x0,x1,y-.02,2.70,top-.38,top,0xa6a59c)
    box(x0,x1,y+1.25,1.42,5.94,6.18,0xa4a095)
    box(x0,x1,y+1.28,1.39,5.84,5.94,0x817d73)
    bay=(x1-x0-.4)/10
    for i in range(10):
        a=x0+.20+i*bay
        b=a+bay
        # Fine silicone joints between the large glass leaves.
        box(a-.014,a+.014,y-.025,.045,.37,top-.38,0x797f7b)
        face(a+.08,b-.08,y+2.42,.39,5.80,0x77766b)
        face(a+.08,b-.08,y+2.42,6.20,top-.4,0x7b7a70)
        if i%2==0:
            # The slender oak tables sit well behind the doors.
            mid=(a+b)/2
            box(mid-.94,mid+.94,y+.80,.64,1.13,1.22,0xa38760)
            for dx in (-.72,.72):
                box(mid+dx-.035,mid+dx+.035,y+1.0,.24,.38,1.13,0x82817a)
            box(mid-.67,mid+.67,y+1.12,.18,1.22,1.25,0x626561)
            box(mid-.88,mid+.88,y+1.55,.61,7.0,7.09,0xa38760)
            for dx in (-.65,.65):
                box(mid+dx-.035,mid+dx+.035,y+1.72,.22,6.18,7.0,0x82817a)
    # Steel head and sill, with a narrow sliding-door track.
    box(x0,x1,y-.06,.16,.30,.40,0x8e9089)
    box(x0,x1,y-.08,.18,top-.42,top-.29,0x969991)
    box(x0-.10,x1+.10,y-.12,3.0,top-.16,top,0xa8a8a0)
    for x in (x0,x1-.13):
        box(x,x+.13,y-.08,2.90,.09,top-.16,0x91948e)
    for x in (x0+4.85*bay,x0+5.15*bay):
        box(x-.018,x+.018,y-.10,.07,1.25,1.76,0x94968c)
    cuts.append((x0-.04,x1+.04,y-.10,y+2.9,.90,top+.20))
    return cuts
