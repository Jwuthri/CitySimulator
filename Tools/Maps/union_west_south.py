"""Powell and Geary frontages for the Union Square mesh repair.

Coordinates are metres in the street-aligned frame. The original roof and
setback massing stay in the scan. The returned boxes remove the old façade
surfaces behind the stone and glazing assemblies.
"""
import math


def build(g):
    cuts = []
    stone = 0xc4b299
    pale = 0xd8c7aa
    edge = 0xe1cfb0
    mortar = 0x82745f
    shade = 0x625b50
    bronze = 0x75644e
    metal = 0x514d43
    glass = [0x344b56, 0x3d535c, 0x405863, 0x314752, 0x465b62]
    red = 0x84333b
    redhi = 0xa7464b
    fabricshade = 0x622a30
    dark = 0x27383d

    # u runs along each street, d points out toward the square.
    def facade(side, plane, lo, hi, top):
        def p(u, z, d=0):
            return (plane+d, u, z) if side == 'W' else (u, plane+d, z)

        def box(u, z, d, w, h, dep, col):
            if min(w, h, dep) <= 0:
                return
            x, y, z = p(u, z, d)
            g.box(x, y, z, dep if side == 'W' else w,
                  w if side == 'W' else dep, h, col)

        def face(u, z, d, w, h, col):
            if w > 0 and h > 0:
                g.quad(p(u,z,d), p(u+w,z,d), p(u+w,z+h,d),
                       p(u,z+h,d), col)

        def text(label, u, z, d, w, h, col):
            x, y, z = p(u,z,d)
            g.text(label,x,y,z,w,h,col,side=side)

        if side == 'W':
            cuts.append((plane-3.65, plane+.70, lo, hi, -1.7, top+.18))
        else:
            cuts.append((lo, hi, plane-3.65, plane+.70, -1.7, top+.18))
        # Closed backing joins both jambs and the original building mass.
        box((lo+hi)/2, (top-1.8)/2, -2.10, hi-lo, top+1.8, 3.10, stone)
        return p, box, face, text

    def awning(p, box, u, z, width, col=red):
        # Sloping canvas, valance, stitched ribs and brackets.
        a, b = u-width/2, u+width/2
        g.quad(p(a,z+.62,.03),p(b,z+.62,.03),
               p(b,z,1.42),p(a,z,1.42),col)
        g.quad(p(a,z,1.42),p(b,z,1.42),p(b,z-.28,1.42),
               p(a,z-.28,1.42),fabricshade)
        for q in range(1, max(2, round(width/.65))):
            t = a+width*q/max(2,round(width/.65))
            g.quad(p(t,z+.63,.03),p(t+.025,z+.63,.03),
                   p(t+.025,z+.015,1.42),p(t,z+.015,1.42),redhi)
        for t in (a,b):
            g.tri(p(t,z-.45,.05),p(t,z,1.42),p(t,z+.62,.03),fabricshade)
            g.tube(p(t,z-.48,.08),p(t,z-.05,1.35),.035,.035,bronze,6)

    def display(p, box, face, u, bottom, width, height, seed):
        # Recessed display with low plinths and shaped leather goods.
        face(u-width/2,bottom,-.48,width,height,dark)
        face(u-width/2+.08,bottom+.07,-.47,width-.16,height-.18,0x34464b)
        face(u-width/2+.11,bottom+height-.20,-.43,width-.22,.055,0xb09a72)
        for q in range(2):
            uu=u+width*(q-.5)*.48
            c=[0x997a59,0x80645a,0xb19a79,0x69594b][(q+seed)%4]
            z=bottom+.25+q*.27
            box(uu,(bottom+z)/2,-.32,width*.37,z-bottom,.27,0x827563)
            box(uu,z,-.32,width*.39,.10,.28,0xa49376)
            # Trapezoidal bag body with a folded side gusset.
            w=min(.66,width*.26)
            low=z+.09
            high=low+w*.60
            a,b=p(uu-w/2,low,-.21),p(uu+w/2,low,-.21)
            c1,d=p(uu+w*.39,high,-.21),p(uu-w*.39,high,-.21)
            g.quad(a,b,c1,d,c)
            g.quad(b,p(uu+w/2,low,-.34),p(uu+w*.39,high,-.34),c1,0x695649)
            g.quad(d,c1,p(uu+w*.39,high,-.34),p(uu-w*.39,high,-.34),0xb59d80)
            face(uu-w*.32,high-w*.20,-.199,w*.64,.025,0x665043)
            face(uu-.035,high-w*.26,-.192,.07,.07,0xc6a66c)
            for j in range(8):
                def handle(i,r):
                    t=math.pi*i/8
                    return p(uu+r*math.cos(t),high+r*math.sin(t),-.255)
                g.quad(handle(j,w*.22),handle(j+1,w*.22),
                       handle(j+1,w*.17),handle(j,w*.17),bronze)
        # A restrained reflected sky band and diagonal reflection facets.
        face(u-width/2,bottom+height*.72,-.19,width,height*.18,0x435b65)
        g.tri(p(u-width/2,bottom+height*.40,-.18),
              p(u-width/2+width*.45,bottom+height*.90,-.18),
              p(u-width/2+width*.20,bottom+height*.40,-.18),0x4b626a)
        for t in (u-width/2,u+width/2):
            box(t,bottom+height/2,-.04,.10,height+.16,.32,bronze)
        for z in (bottom,bottom+height):
            box(u,z,-.04,width+.10,.12,.32,bronze)
        box(u,bottom+height*.58,-.035,width,.075,.30,bronze)

    def portal(side, plane, u, width, label):
        def p(t,z,d):
            return (plane+d,t,z) if side=='W' else (t,plane+d,z)
        def box(t,z,d,w,h,depth,col):
            x,y,z=p(t,z,d)
            g.box(x,y,z,depth if side=='W' else w,
                  w if side=='W' else depth,h,col)
        def face(t,z,d,w,h,col):
            g.quad(p(t,z,d),p(t+w,z,d),p(t+w,z+h,d),p(t,z+h,d),col)
        # Limestone vestibule, bronze double doors, transom and door pulls.
        box(u,2.92,.17,width,5.65,.38,pale)
        door=min(3.25,width-.9)
        face(u-door/2,.61,.37,door,4.58,0x344b54)
        face(u-door/2,4.25,.38,door,.75,0x4f626a)
        if width>5:
            for a,b in ((u-width/2+.53,u-door/2-.08),
                        (u+door/2+.08,u+width/2-.53)):
                if b>a:
                    face(a,.72,.37,b-a,4.22,0x415963)
                    box((a+b)/2,3.87,.45,b-a,.09,.18,bronze)
        for t in (u-door/2,u,u+door/2):
            box(t,2.89,.45,.12,4.57,.20,bronze)
        for z in (.64,4.18,5.19):
            box(u,z,.45,door+.12,.13,.20,bronze)
        for t in (u-.22,u+.22):
            g.tube(p(t,1.72,.65),p(t,2.48,.65),.045,.045,0xc1a16a,8)
            for z in (1.77,2.43):
                g.tube(p(t,z,.45),p(t,z,.65),.035,.035,bronze,6)
        for t in (u-width/2+.22,u+width/2-.22):
            box(t,2.95,.20,.44,5.9,.73,edge)
            box(t,.46,.25,.61,.55,.86,stone)
            box(t,5.53,.25,.62,.30,.85,edge)
        box(u,5.72,.24,width+.28,.39,.89,edge)
        # A shallow segmental glass canopy with bronze ribs and suspension rods.
        span=width+.65
        reach=5.1 if side=='S' else 2.65
        def roof(t,d,under=0):
            h=6.12+.28*math.cos((t-u)*math.pi/span)-.12*d-under
            return p(t,h,d)
        for i in range(12):
            a=u-span/2+span*i/12
            b=u-span/2+span*(i+1)/12
            g.quad(roof(a,.14),roof(b,.14),roof(b,reach),roof(a,reach),0x556b70)
            g.quad(roof(a,reach),roof(b,reach),roof(b,reach,.18),
                   roof(a,reach,.18),bronze)
            if i%2==0:
                g.tube(roof(a,.14),roof(a,reach),.035,.035,bronze,6)
        for t in (u-span/2,u+span/2):
            g.tube(roof(t,.14),roof(t,reach),.065,.065,bronze,8)
        for t in (u-span*.40,u+span*.40):
            g.tube(p(t,7.75,.10),roof(t,reach-.10),.045,.045,bronze,8)
        box(u,5.63,.71,min(width,6.4),.48,.24,dark)
        x,y,z=p(u,5.63,.85)
        g.text(label,x,y,z,min(width-.3,6.0),.36,0xe9d9b9,side=side)

    def hotel(lo, hi, plane, top, entrance=False, recessed=False):
        p, box, face, text = facade('W',plane,lo,hi,top)
        length=hi-lo
        base=6.2
        # Rusticated base with a deep glazed arcade.
        box((lo+hi)/2,.12,-.12,length,.48,.76,mortar)
        n=max(2,round(length/3.55))
        step=length/n
        for k in range(n):
            u=lo+(k+.5)*step
            w=step*.70
            display(p,box,face,u,.66,w,4.10,k)
            box(lo+k*step,3.1,-.16,step-w-.06,6.1,.68,pale)
            # Segmental stone heads above the glazed arcade.
            spring=4.02
            for j in range(12):
                a,b=math.pi*j/12,math.pi*(j+1)/12
                def arc(t, extra=0):
                    return p(u+(w/2+extra)*math.cos(t),
                             spring+(.72+extra)*math.sin(t),.10)
                aa,bb=arc(a),arc(b)
                g.quad(aa,bb,arc(b,.16),arc(a,.16),pale)
                g.quad(aa,bb,p(u+(w/2)*math.cos(b),4.96,.10),
                       p(u+(w/2)*math.cos(a),4.96,.10),stone)
            # Horizontal joints in the stone piers.
            for z in (1.3,2.4,3.5,4.6,5.7):
                face(lo+k*step-(step-w)*.39,z,.19,(step-w)*.78,.045,mortar)
            if not recessed and not (entrance and abs(u-(lo+hi)/2)<2.8):
                awning(p,box,u,4.95,step*.91,red if k%3 else redhi)
        box(hi,3.1,-.16,.24,6.2,.68,pale)
        box((lo+hi)/2,5.84,-.02,length,.42,.78,pale)
        box((lo+hi)/2,6.18,.04,length,.22,.92,edge)
        if entrance:
            u=(lo+hi)/2
            portal('W',plane,u,min(7.6,length-.8),'WESTIN ST FRANCIS')
        rows=max(1,round((top-base-2.0)/4.15))
        pitch=(top-base-2.0)/rows
        bays=max(2,round(length/3.35))
        cell=length/bays
        # Masonry piers and spandrels stand forward of the glass.
        for row in range(rows):
            z=base+row*pitch
            bottom=z+pitch*.21
            hh=pitch*.60
            box((lo+hi)/2,z+(bottom-z)/2,-.22,length,bottom-z,.52,stone)
            box((lo+hi)/2,(bottom+hh+z+pitch)/2,-.22,length,
                z+pitch-bottom-hh,.52,stone)
            face(lo,z+.06,.047,length,.038,mortar)
            face(lo,z+pitch-.12,.047,length,.035,mortar)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.55
                box(lo+k*cell,(bottom+bottom+hh)/2,-.22,
                    cell-ww,hh,.52,stone)
                if row>1:
                    # Fine coursing on the projecting limestone piers.
                    for course in range(1,4):
                        face(lo+k*cell-(cell-ww)*.45,
                             bottom+hh*course/4,.047,(cell-ww)*.90,.032,mortar)
                face(u-ww/2,bottom,-.455,ww,hh,glass[(row*7+k*3)%len(glass)])
                face(u-ww/2,bottom+hh*.73,-.445,ww,hh*.18,0x4b6068)
                # Deep reveals, framed sash and projecting stone sill.
                for t in (u-ww/2,u+ww/2):
                    box(t,bottom+hh/2,-.25,.10,hh,.42,bronze)
                box(u,bottom+hh*.52,-.30,ww,.085,.23,bronze)
                box(u,bottom+hh/2,-.30,.065,hh,.23,bronze)
                box(u,bottom-.08,.06,ww+.29,.20,.75,pale)
                if row in (0,rows-1):
                    box(u,bottom+hh+.11,.015,ww+.35,.20,.66,pale)
            box(hi,z+pitch*.5,-.22,cell*.16,pitch,.52,stone)
            if row in (1,rows-2):
                box((lo+hi)/2,z+pitch-.06,.01,length,.19,.65,pale)
        box((lo+hi)/2,top-1.02,-.18,length,1.95,.60,pale)
        box((lo+hi)/2,top-.52,.05,length,.18,.84,mortar)
        box((lo+hi)/2,top-.23,.13,length,.43,1.05,edge)
        for k in range(max(1,round(length/.85))):
            u=lo+(k+.5)*length/max(1,round(length/.85))
            box(u,top-.78,.12,.27,.32,.66,pale)

    hotel(-41.4,-26.4,-83.25,53.0)
    hotel(-26.4,-15.7,-99.35,52.8,recessed=True)
    hotel(-15.7,.1,-83.10,53.0,entrance=True)
    hotel(.1,10.2,-99.80,52.8,recessed=True)
    hotel(10.2,42.8,-82.90,53.0)

    def return_wall(y, sign):
        # The short elevations inside the hotel's light courts.
        x0,x1=-99.35,-83.25
        a,b=sorted((y-sign*1.55,y+sign*.65))
        cuts.append((x0,x1,a,b,-1.7,53.15))
        def p(x,z,d): return (x,y+sign*d,z)
        def box(x,z,d,w,h,depth,col):
            g.box(x,y+sign*d,z,w,depth,h,col)
        def face(x,z,d,w,h,col):
            g.quad(p(x,z,d),p(x+w,z,d),p(x+w,z+h,d),p(x,z+h,d),col)
        box((x0+x1)/2,25.6,-.93,x1-x0,54.8,1.23,stone)
        box((x0+x1)/2,6.2,-.16,x1-x0,.42,.65,pale)
        box((x0+x1)/2,52.75,-.09,x1-x0,.48,.88,edge)
        for row in range(11):
            z=6.6+row*4.12
            for k in range(5):
                u=x0+(k+.5)*(x1-x0)/5
                face(u-.82,z+.55,-.29,1.64,2.45,glass[(row+k)%5])
                face(u-.82,z+2.35,-.27,1.64,.4,0x4a5a60)
                for t in (u-.85,u+.85):
                    box(t,z+1.77,-.14,.12,2.58,.35,pale)
                box(u,z+1.74,-.19,1.68,.085,.25,bronze)
                box(u,z+.46,-.04,1.96,.18,.59,pale)
            box((x0+x1)/2,z+.06,-.16,x1-x0,.13,.51,pale)

    for y,sign in ((-26.4,1),(-15.7,-1),(.1,1),(10.2,-1)):
        return_wall(y,sign)

    # Remove scan fragments projecting into the light courts and over the
    # sidewalk. The replacement paving follows the uphill Powell Street grade.
    for lo,hi,plane in ((-41.4,-26.4,-83.25),(-26.4,-15.7,-99.35),
                        (-15.7,.1,-83.10),(.1,10.2,-99.80),
                        (10.2,42.8,-82.90)):
        court=plane < -95
        cuts.append((plane-.08,-80.0,lo,hi,-1.7,18.0 if court else 9.0))
        def paving(x,y):
            return (x,y,.018*y-.04)
        for j in range(max(1,round((hi-lo)/1.7))):
            n=max(1,round((hi-lo)/1.7))
            a,b=lo+(hi-lo)*j/n,lo+(hi-lo)*(j+1)/n
            g.quad(paving(plane-.06,a),paving(-80,a),paving(-80,b),
                   paving(plane-.06,b),0xb4ac9a if j%3 else 0xbab09c)
            ca,cb=paving(-80.18,a),paving(-80.18,b)
            da,db=paving(-80,a),paving(-80,b)
            g.quad((ca[0],ca[1],ca[2]+.08),(da[0],da[1],da[2]+.08),
                   (db[0],db[1],db[2]+.08),(cb[0],cb[1],cb[2]+.08),0xcac0ae)
            g.quad(da,db,(db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0x918a7c)
        if court:
            portal('W',plane,(lo+hi)/2,min(6.5,hi-lo-1.0),'ST FRANCIS')

    def star(p, u, z, d, radius, col):
        points=[]
        for i in range(10):
            a=math.pi*i/5
            r=radius if i%2==0 else radius*.43
            points.append(p(u+r*math.sin(a),z+r*math.cos(a),d))
        for a,b in zip(points,points[1:]+points[:1]):
            g.tri(p(u,z,d),a,b,col)

    def shop_base(p, box, face, text, lo, hi, label=None, modern=False):
        n=max(2,round((hi-lo)/4.8))
        cell=(hi-lo)/n
        box((lo+hi)/2,.13,-.12,hi-lo,.52,.78,shade)
        for k in range(n):
            u=lo+(k+.5)*cell
            ww=cell-.63
            display(p,box,face,u,.66,ww,4.55,k+2)
            box(lo+k*cell,3.1,-.15,.55,6.2,.73,pale)
            if modern:
                # Stainless steel transom and recessed double-door leaves.
                face(u-ww/2,5.28,-.09,ww,.68,0x45555a)
                box(u,2.8,-.005,.09,4.3,.28,bronze)
                for t in (u-.19,u+.19):
                    box(t,2.0,.08,.045,.67,.15,edge)
            else:
                face(u-ww/2,5.3,-.10,ww,.54,0x4e5654)
        box(hi,3.1,-.15,.28,6.2,.73,pale)
        box((lo+hi)/2,6.05,-.03,hi-lo,.52,.83,pale)
        if label:
            u=(lo+hi)/2
            box(u,5.69,.20,min(10,hi-lo-.8),.60,.34,dark)
            text(label,u,5.69,.39,min(9.1,hi-lo-1.2),.42,0xe8d9bd)

    def macys_stone(lo, hi, plane, top):
        p, box, face, text=facade('S',plane,lo,hi,top)
        # This wing is a pale, regular masonry grid with deeply set sash.
        box((lo+hi)/2,(top-1.8)/2,-2.1,hi-lo,top+1.8,3.1,0xb7b5ad)
        shop_base(p,box,face,text,lo,hi,modern=True)
        rows=8
        pitch=(top-10.0)/rows
        bays=max(3,round((hi-lo)/3.95))
        cell=(hi-lo)/bays
        for r in range(rows):
            z=6.4+r*pitch
            bottom=z+pitch*.17
            hh=pitch*.59
            box((lo+hi)/2,(z+bottom)/2,-.22,hi-lo,bottom-z,.52,0xc1bdb4)
            box((lo+hi)/2,(bottom+hh+z+pitch)/2,-.22,hi-lo,
                z+pitch-bottom-hh,.52,0xc1bdb4)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.50
                box(lo+k*cell,bottom+hh/2,-.22,cell-ww,hh,.52,0xc1bdb4)
                face(u-ww/2,bottom,-.46,ww,hh,glass[(r+k*2)%5])
                face(u-ww/2,bottom+hh*.72,-.45,ww,hh*.18,0x4b606a)
                for t in (u-ww/2,u+ww/2):
                    box(t,bottom+hh/2,-.23,.11,hh,.43,0x89877d)
                box(u,bottom+hh*.51,-.29,ww,.075,.28,0x787970)
                box(u,bottom-.10,.015,ww+.28,.18,.64,0xd0c9bb)
                # Thin masonry bed joints continue between the openings.
                face(lo,z+.02,.045,hi-lo,.028,0x99978e)
            box(hi,z+pitch/2,-.22,.22,pitch,.52,0xc1bdb4)
        box((lo+hi)/2,top-1.6,-.18,hi-lo,3.05,.60,0xc7c3b9)
        box((lo+hi)/2,top-.19,.08,hi-lo,.36,.88,0xd3cfc4)
        u=(lo+hi)/2
        # Enamel sign and red star on the upper parapet.
        text("MACY'S",u+.6,top-1.75,.17,min(9.8,hi-lo-3),1.65,0x353b3e)
        star(p,u-min(5.9,(hi-lo)*.38),top-1.75,.19,.70,0xa62d3a)
        # A vertical blade sign on the outside corner.
        if hi-lo>18:
            u=hi-.70
            box(u,17.4,.24,1.24,13.3,.55,0x343e46)
            for j,ch in enumerate("MACY'S"):
                text(ch,u,22.7-j*2.12,.54,.79,1.28,0xe4d9cb)

    def macys_glass(lo,hi,plane,top,sign=False):
        p,box,face,text=facade('S',plane,lo,hi,top)
        box((lo+hi)/2,(top-1.8)/2,-2.1,hi-lo,top+1.8,3.1,0x666c70)
        shop_base(p,box,face,text,lo,hi,modern=True)
        # Curtain wall with metal spandrels and a fine grid of glazing bars.
        rows=6
        pitch=(top-9.7)/rows
        bays=max(3,round((hi-lo)/2.0))
        cell=(hi-lo)/bays
        for row in range(rows):
            z=6.4+row*pitch
            box((lo+hi)/2,z+.21,-.10,hi-lo,.42,.65,0x81868a)
            box((lo+hi)/2,z+.47,.02,hi-lo,.075,.70,0x9a9b99)
            for k in range(bays):
                u=lo+(k+.5)*cell
                c=[0x344853,0x3b515d,0x425964,0x394e59,0x475c65][(k//3+row*2)%5]
                h=pitch-.57
                face(u-cell*.5,z+.51,-.42,cell,h,c)
                face(u-cell*.5+.04,z+.51+h*.71,-.40,cell-.08,h*.13,0x4c616b)
                if (k+row*3)%5==0:
                    g.tri(p(u-cell*.43,z+.58,-.39),
                          p(u+cell*.36,z+.51+h*.70,-.39),
                          p(u+cell*.05,z+.58,-.39),0x475d67)
                box(lo+k*cell,z+.51+h/2,-.19,.075,h,.47,0x68767a)
                if k%3==0:
                    box(u-cell/2,z+.51+h/2,-.06,.15,h,.62,0x788287)
            box(hi,z+pitch/2,-.15,.14,pitch,.55,0x7d8586)
        box((lo+hi)/2,top-1.55,-.15,hi-lo,3.05,.69,0x53616b)
        box((lo+hi)/2,top-.17,.01,hi-lo,.34,.92,0x888c8b)
        if sign:
            u=(lo+hi)/2
            text("MACY'S",u+.5,top-1.6,.21,min(9.0,hi-lo-2.5),1.47,0xe3d8c5)
            star(p,u-min(5.1,(hi-lo)*.37),top-1.6,.23,.61,0xb43740)

    def historic_shop(lo,hi,plane,top):
        p,box,face,text=facade('S',plane,lo,hi,top)
        shop_base(p,box,face,text,lo,hi)
        rows=max(2,round((top-8.1)/3.9))
        pitch=(top-8.1)/rows
        bays=max(2,round((hi-lo)/3.25))
        cell=(hi-lo)/bays
        for row in range(rows):
            z=6.35+row*pitch
            box((lo+hi)/2,z+.08,-.15,hi-lo,.17,.62,pale)
            for k in range(bays):
                u=lo+(k+.5)*cell
                ww=cell*.58
                h=pitch*.70
                face(u-ww/2,z+.37,-.43,ww,h,glass[(k+row*3)%5])
                face(u-ww/2,z+.37+h*.75,-.41,ww,h*.13,0x4c6167)
                for t in (u-ww/2,u+ww/2):
                    box(t,z+.37+h/2,-.15,.18,h+.18,.62,pale)
                box(u,z+.37+h*.50,-.30,ww,.075,.31,bronze)
                box(u,z+.28,.03,ww+.30,.20,.78,edge)
                if row==rows-1:
                    box(u,z+.40+h,.02,ww+.36,.18,.69,pale)
            box(hi,z+pitch/2,-.22,.28,pitch,.52,stone)
        box((lo+hi)/2,top-1.0,-.16,hi-lo,1.95,.70,pale)
        box((lo+hi)/2,top-.19,.09,hi-lo,.36,.94,edge)
        n=max(2,round((hi-lo)/.95))
        for k in range(n):
            box(lo+(k+.5)*(hi-lo)/n,top-.56,.11,.24,.28,.63,pale)

    # Geary Street. The flagship has two different street elevations.
    macys_stone(20.0,63.0,-62.20,47.2)
    macys_glass(-39.0,-15.0,-62.85,34.7)
    macys_glass(-15.0,0.0,-65.55,34.7,True)
    macys_glass(0.0,20.0,-62.75,34.7)
    historic_shop(-61.0,-39.0,-62.20,26.0)
    historic_shop(-111.3,-81.9,-62.25,32.1)
    # Glazed returns close the deep central bay of the flagship.
    for x,sign in ((-15,1),(0,-1)):
        a,b=sorted((x-sign*1.0,x+sign*.64))
        cuts.append((a,b,-65.55,-62.72,-1.7,34.85))
        def rp(y,z,d): return (x+sign*d,y,z)
        g.box(x-sign*.48,(-65.55-62.72)/2,16.5,.95,2.83,36.4,0x667176)
        for row in range(6):
            z=6.4+row*(34.7-9.7)/6
            for k in range(2):
                y=-65.55+k*2.83/2
                g.quad(rp(y+.06,z+.48,.01),rp(y+1.35,z+.48,.01),
                       rp(y+1.35,z+3.98,.01),rp(y+.06,z+3.98,.01),
                       glass[(row+k)%5])
            g.box(x+sign*.02,(-65.55-62.72)/2,z+.22,.23,2.83,.40,0x81868a)
        for y in (-65.55,-64.135,-62.72):
            g.box(x+sign*.02,y,20.4,.20,.10,27.9,0x788287)
    # Clear scan cars, poles and the fused canopy along the Geary sidewalk.
    # Each cut meets the backed façade above and is closed by graded paving.
    for lo,hi,plane in ((-111.3,-81.9,-62.25),(-61,-39,-62.20),
                         (-39,-15,-62.85),(-15,0,-65.55),
                         (0,20,-62.75),(20,63,-62.20)):
        cuts.append((lo,hi,plane-.08,-58.5,-1.7,9.0))
        n=max(1,round((hi-lo)/1.8))
        def pavement(x,y):
            return (x,y,.47+.0038*x-.018*(y+62))
        for j in range(n):
            a,b=lo+(hi-lo)*j/n,lo+(hi-lo)*(j+1)/n
            g.quad(pavement(a,plane-.06),pavement(b,plane-.06),
                   pavement(b,-58.5),pavement(a,-58.5),
                   0xb4ad9e if j%3 else 0xbab2a2)
            ca,cb=pavement(a,-58.67),pavement(b,-58.67)
            da,db=pavement(a,-58.5),pavement(b,-58.5)
            g.quad((ca[0],ca[1],ca[2]+.08),(cb[0],cb[1],cb[2]+.08),
                   (db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0xcac0ae)
            g.quad(da,db,(db[0],db[1],db[2]+.08),(da[0],da[1],da[2]+.08),0x918a7c)
    # The captured marquee protrudes above the center bay and its jambs.
    cuts.append((-15.02,.02,-65.75,-59.8,7.3,34.8))
    for x in (-15,0):
        g.box(x,-64.35,17.35,.24,3.2,34.7,0x65727a)
        for floor in range(7):
            g.box(x,-64.27,6.47+floor*4.14,.31,3.25,.18,0x8a9290)
    portal('S',-65.55,-7.5,9.1,"MACY'S")
    return cuts
