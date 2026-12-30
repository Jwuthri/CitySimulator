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

def build(g):
    cuts = []

    def box(x0, x1, yfront, depth, z0, z1, color):
        if x1 > x0 and z1 > z0:
            g.box((x0+x1)/2, yfront+depth/2, (z0+z1)/2,
                  x1-x0, depth, z1-z0, color)

    def face(x0, x1, y, z0, z1, color):
        if x1 > x0 and z1 > z0:
            g.quad((x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1),color)

    def pane(x0, x1, y, z0, z1, seed):
        # Tinted glazing with a restrained reflected sky band and a dark sill.
        face(x0,x1,y,z0,z1,GLASS[seed % len(GLASS)])
        w, h = x1-x0, z1-z0
        if seed % 4 != 0:
            c = (0x607078,0x65747a,0x596971)[seed % 3]
            g.quad((x0+w*.10,y-.008,z1-h*.30),
                   (x0+w*.30,y-.008,z1-h*.31),
                   (x0+w*.70,y-.008,z1-h*.03),
                   (x0+w*.49,y-.008,z1-h*.03),c)
        face(x0,x1,y-.011,z0,z0+h*.075,0x38474c)
        if seed % 5 == 1:
            face(x0+w*.06,x0+w*.22,y-.012,z0+h*.09,z1-h*.10,0x586365)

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

    def mannequin(x,y,z,cloth):
        # Tailored display form with a small head, shaped shoulders and stand.
        tube((x,y,z),(x,y,z+.035),.23,.23,0x645c4c)
        tube((x,y,z+.035),(x,y,z+.63),.027,.027,0xa6987b,6)
        tube((x,y,z+.53),(x,y,z+.84),.29,.19,cloth)
        tube((x,y,z+.84),(x,y,z+1.20),.19,.24,cloth)
        tube((x,y,z+1.20),(x,y,z+1.28),.24,.105,cloth)
        tube((x,y,z+1.28),(x,y,z+1.38),.067,.067,0xb9aa91)
        tube((x,y,z+1.38),(x,y,z+1.56),.105,.09,0xd0c1a6)
        tube((x,y,z+1.56),(x,y,z+1.61),.09,.035,0xd0c1a6)
        for d in (-1,1):
            tube((x+d*.21,y,z+1.19),(x+d*.29,y,z+.93),.071,.052,cloth,6)
            tube((x+d*.29,y,z+.93),(x+d*.28,y-.045,z+.76),.05,.036,cloth,6)

    def jewel_form(x,y,z,accent):
        # Velvet necklace bust and a fine gold chain.
        tube((x,y,z),(x,y,z+.045),.20,.20,0x827257)
        tube((x,y,z+.045),(x,y,z+.30),.115,.22,0x36383a)
        tube((x,y,z+.30),(x,y,z+.43),.22,.075,0x36383a)
        tube((x,y,z+.43),(x,y,z+.49),.075,.066,0x36383a)
        pts=[(x-.17,y-.14,z+.33),(x-.10,y-.204,z+.24),
             (x,y-.22,z+.19),(x+.10,y-.204,z+.24),(x+.17,y-.14,z+.33)]
        for a,b in zip(pts,pts[1:]):
            tube(a,b,.012,.012,accent,6)
        g.tri((x,y-.226,z+.13),(x-.035,y-.224,z+.18),(x,y-.226,z+.21),0xd5e2df)
        g.tri((x,y-.226,z+.13),(x,y-.226,z+.21),(x+.035,y-.224,z+.18),0xf1e6cf)

    def storefront(x0, x1, y, ztop, stone, sign, count, seed):
        # Recess the display wall behind the piers and frame each opening.
        box(x0,x1,y+.55,.17,.10,ztop,0x494239)
        box(x0,x1,y-.15,.87,.10,.49,SHADOW)
        box(x0,x1,y-.08,.81,ztop-.94,ztop,BRONZE)
        width=(x1-x0)/count
        for i in range(count+1):
            x=x0+i*width
            box(max(x0,x-.19),min(x1,x+.19),y-.15,.88,.48,ztop-.90,stone)
            box(max(x0,x-.22),min(x1,x+.22),y-.22,.94,.49,.73,stone)
        for i in range(count):
            a=x0+i*width+.22
            b=x0+(i+1)*width-.22
            if b<=a: continue
            mid=(a+b)/2
            # Shallow warm back panels, a floor and a lit ceiling in each bay.
            back=0x24343e if i%3 else 0x2a373e
            face(a,b,y+.53,.52,ztop-.95,back)
            face(a+.10,b-.10,y+.515,1.03,ztop-1.12,0x344c56 if i%2 else 0x384d54)
            # High light on the glass and inset showcase, behind the dressing.
            w=b-a
            face(a+.10,b-.10,y+.48,ztop-1.91,ztop-1.47,0x546974)
            g.quad((a+.05,y+.42,1.65),(a+w*.13,y+.42,1.65),
                   (a+w*.58,y+.42,ztop-1.30),(a+w*.46,y+.42,ztop-1.30),0x536871)
            if sign=='TIFFANY & CO.' and i!=count//2:
                face(a+.22,b-.22,y+.395,.84,2.31,0x89b2ac)
                face(a+.26,b-.26,y+.39,.89,2.25,0x527b7b)
                box(a+.16,b-.16,y+.03,.40,2.29,2.36,0xe2cda6)
                for f in (.35,.65):
                    x=a+w*f
                    box(x-.015,x+.015,y-.025,.36,.85,2.29,0xb49e7d)
            box(a,b,y-.08,.66,.49,.61,0x8b806b)
            box(a,b,y-.08,.65,ztop-1.06,ztop-.94,0x9a896d)
            for j in range(3):
                lx=a+(b-a)*(.18+j*.32)
                box(lx-.085,lx+.085,y+.12,.17,ztop-1.09,ztop-1.055,0xe7d6aa)
            # Bronze jambs, transom, plinth and door threshold.
            for x in (a,b-.07):
                box(x,x+.07,y-.18,.28,.61,ztop-.93,BRONZE)
            box(a,b,y-.18,.27,.60,.72,BRONZE)
            box(a,b,y-.18,.27,ztop-1.29,ztop-1.19,BRONZE)
            if i == count//2:
                box(mid-.045,mid+.045,y-.19,.27,.65,ztop-1.19,BRONZE)
                for x in (mid-.15,mid+.15):
                    tube((x,y-.23,1.34),(x,y-.23,1.88),.025,.025,0xbca475,6)
                box(a,b,y-.25,.32,.49,.56,0xaaa08a)
            else:
                # Each window gets an individual arrangement.
                pw=(b-a)*.76
                left,right=mid-pw/2,mid+pw/2
                box(left,right,y+.03,.46,.64,.89,0x9b8d72)
                if sign=='TIFFANY & CO.':
                    for j in range(3):
                        x=left+pw*(.19+j*.31)
                        h=.09+.09*((i+j)%3)
                        box(x-.19,x+.19,y+.05,.34,.90,.90+h,0x7ca8a2)
                        jewel_form(x,y+.19,.90+h,0xcab080)
                elif sign=='SAKS FIFTH AVENUE':
                    mannequin(mid,y+.25,.90,(0x716659,0x575e62,0xa48b75)[i%3])
                    if pw>2.0:
                        x=left+.22
                        box(x-.17,x+.17,y+.06,.32,.90,1.15,0x827761)
                        box(x-.14,x+.14,y+.08,.28,1.15,1.35,0x6b5244)
                else:
                    for j in range(2):
                        x=left+pw*(.24+j*.52)
                        box(x-.22,x+.22,y+.06,.32,.90,1.08,0x88795e)
                        box(x-.15,x+.15,y+.09,.25,1.08,1.39+.09*((i+j)%2),
                            (0x986c56,0x697769,0xafa087)[(i+j)%3])
            # Narrow reflection in the transom leaves the display visible.
            face(a+.08,b-.08,y-.045,ztop-1.17,ztop-.98,0x637176)
            g.quad((a+.14,y-.05,ztop-1.16),(a+(b-a)*.24,y-.05,ztop-1.16),
                   (a+(b-a)*.36,y-.05,ztop-.99),(a+(b-a)*.26,y-.05,ztop-.99),0x7a8585)
        box(x0,x1,y-.29,.99,ztop-.90,ztop,BRONZE)
        if sign:
            g.text(sign,(x0+x1)/2,y-.305,ztop-.48,
                   min(x1-x0-1, len(sign)*.49),.44,0xe6ddc5,side='N')
        box(x0-.10,x1+.10,y-.39,1.11,ztop,ztop+.20,stone)
        if sign=='SAKS FIFTH AVENUE' or sign=='GALLERY':
            # Shallow arched bronze entry moulding under the canopy.
            radius=min(width*.40,1.55)
            mid=x0+(count//2+.5)*width
            spring=ztop-1.70
            for k in range(16):
                a=math.pi*k/16
                b=math.pi*(k+1)/16
                def arc(t,r):
                    return (mid+r*math.cos(t),y-.22,spring+.52*r*math.sin(t))
                g.quad(arc(a,radius),arc(b,radius),arc(b,radius+.09),arc(a,radius+.09),0xa38d64)

    def straight(x0,x1,y,top,stone,trim,kind,sign,ground,stories,bays):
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
             'saks','SAKS FIFTH AVENUE',5.25,5,12)
    g.text('SAKS FIFTH AVENUE',-37.7,61.745,29.52,24,.68,0x393b37,side='N')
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
             'tiffany','TIFFANY & CO.',5.45,10,6)
    # A restrained Tiffany-blue entrance surround.
    box(-5.65,1.0,61.89,.28,.50,.67,0x83aead)
    # Small adjoining masonry shops.
    straight(9.02,20.38,62.22,18.65,0xbda47d,0xdac5a2,
             'shop','POST STREET',4.7,4,4)
    straight(20.45,26.94,62.22,18.80,0xc6bcaa,0xe2d6bf,
             'shop','GALLERY',4.7,4,3)

    # Apple Union Square. Tall sliding glass doors, a steel perimeter and a
    # two-level interior suggested through the reflective glass.
    x0,x1,y,top=27.08,60.85,61.33,13.30
    # Set the interior wall behind the full-height sliding glass portals.
    box(x0,x1,y+.64,.12,.08,top,0x38494d)
    box(x0,x1,y-.02,.79,.08,.38,0x92918a)
    box(x0,x1,y-.02,.79,top-.55,top,0xa7aaa4)
    bay=(x1-x0-.5)/10
    for i in range(10):
        a=x0+.25+i*bay
        b=a+bay
        face(a+.04,b-.04,y+.615,.40,top-.55,0x465b61 if i%3 else 0x536469)
        # Back wall panels, ceiling rails and a mezzanine.
        face(a+.16,b-.16,y+.60,6.48,top-.8,0x50646a if i%2 else 0x58696b)
        box(a+.05,b-.05,y+.03,.65,5.78,6.10,0x9b9c91)
        box(a+.05,b-.05,y+.05,.64,5.68,5.78,0x606e6d)
        for z in (5.64,top-.61):
            box(a+.28,b-.28,y+.20,.33,z,z+.035,0xd9d4b8)
        if i not in (4,5):
            # Oak display tables and angled screens sit behind the front frame.
            mid=(a+b)/2
            for level in (0,1):
                z=.42 if level==0 else 6.18
                box(mid-1.05,mid+1.05,y+.10,.43,z+.86,z+.98,0xb99a69)
                for dx in (-.77,.77):
                    box(mid+dx-.045,mid+dx+.045,y+.19,.24,z,z+.86,0x888d84)
                for dx in (-.56,0,.56):
                    x=mid+dx
                    box(x-.17,x+.17,y+.15,.30,z+.98,z+1.015,0x858c87)
                    box(x-.15,x+.15,y+.32,.045,z+1.015,z+1.24,0x687a81)
                    face(x-.123,x+.123,y+.312,z+1.04,z+1.21,0x7b9499)
        # Slender glass reflections are confined to the upper panes.
        g.quad((a+.12,y-.015,top-.84),(a+bay*.23,y-.015,top-.84),
               (a+bay*.56,y-.015,top-1.46),(a+bay*.43,y-.015,top-1.46),0x708084)
        box(a-.035,a+.035,y-.16,.22,.30,top-.30,0x87918e)
    for z in (.30,6.15,top-.42):
        box(x0,x1,y-.19,.27,z,z+.12,0x89928e)
    box(x0-.10,x1+.10,y-.26,3.25,top-.30,top,0xb0b3ac)
    for x in (x0,x1-.13):
        box(x,x+.13,y-.13,3.15,.09,top-.30,0x8e9691)
    for x in (x0+4.82*bay,x0+5.18*bay):
        box(x-.035,x+.035,y-.25,.08,1.35,2.15,0xb7b8aa)
    cuts.append((x0-.04,x1+.04,y-.10,y+2.9,.90,top+.20))
    return cuts
